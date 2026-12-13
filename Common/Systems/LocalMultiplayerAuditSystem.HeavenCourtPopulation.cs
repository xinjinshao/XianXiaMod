using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Content.Biomes;
using XianXia.Content.Items.HandGenerated;
using XianXia.Content.Items.Materials;
using XianXia.Content.NPCs.Enemies;
using XianXia.Content.Tiles;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private const int HeavenCourtPopulationStep = 214;
    private const int CourtBaselineTicks = 3600, CourtUnlockedTicks = 7200;
    private const int CourtHarvestInterval = 180;
    private Point? courtPopulationFloor;
    private bool courtPopulationReady, courtPopulationStarted, courtPopulationUnlocked, courtPopulationDone;
    private bool courtHarvestEnabled, courtHarvestSampling;
    private bool courtRecoveryEnabled, courtRecoverySampling;
    private bool shallowPopulation;
    private bool shallowContactMode;
    private bool courtPreviousHardmode, courtPreviousPlantera, courtPreviousGolem;
    private int courtPopulationTicks, courtCandidates, courtPeak, courtPopulationSum;
    private int courtHarvestInitial, courtDecrees, courtJade, courtFragments;
    private readonly int[] populationSightings = new int[3];
    private readonly int[] populationKills = new int[3];
    private readonly HashSet<ModNPC> courtSeenEnemies = new();

    private void CheckHeavenCourtPopulation(bool server, Player owner, Player peer, Player local)
    {
        if (!owner.active || owner.dead || !peer.active || peer.dead) return;
        string shared = Directory.GetParent(Path.TrimEndingDirectorySeparator(Main.SavePath)).FullName;
        string location = Path.Combine(shared, "heaven-court-population.txt");
        if (courtPopulationFloor == null)
        {
            shallowPopulation = File.Exists(Path.Combine(Main.SavePath, "shallow-population.enabled"));
            shallowContactMode = shallowPopulation && File.Exists(Path.Combine(Main.SavePath, "shallow-contact.enabled"));
            if (server)
            {
                IEnumerable<Rectangle> sites = shallowPopulation
                    ? ModContent.GetInstance<ShallowSpiritChamberSystem>().Spans.Keys
                    : ModContent.GetInstance<FallenHeavenCourtSystem>().Connectors.Keys;
                var courts = sites.OrderBy(site => site.X).ThenBy(site => site.Y).ToArray();
                string selection = Path.Combine(Main.SavePath, "heaven-population.enabled");
                string requested = File.ReadAllText(selection).Trim();
                int courtNumber = 1;
                if (requested.Length != 0 && !int.TryParse(requested, out courtNumber)
                    || courtNumber < 1 || courtNumber > courts.Length)
                {
                    FailWipe($"Requested connected {(shallowPopulation ? "shallow chamber" : "heaven court")} is missing: requested={requested}, available={courts.Length}");
                    return;
                }
                if (shallowPopulation && Main.hardMode)
                {
                    FailWipe("Early shallow population sampling requires a pre-Hardmode world");
                    return;
                }
                Rectangle area = courts[courtNumber - 1];
                courtPopulationFloor = shallowPopulation
                    ? new Point(area.Center.X, area.Top + ShallowSpiritChamberSystem.FloorRow)
                    : new Point(area.Center.X + 4, area.Bottom - FallenHeavenCourtSystem.FloorDepth);
                Point point = courtPopulationFloor.Value;
                File.WriteAllText(location + ".tmp", $"{point.X},{point.Y}");
                File.Move(location + ".tmp", location, true);
                courtPreviousHardmode = Main.hardMode;
                courtPreviousPlantera = NPC.downedPlantBoss;
                courtPreviousGolem = NPC.downedGolemBoss;
                courtHarvestEnabled = File.Exists(Path.Combine(Main.SavePath, "heaven-population-harvest.enabled"));
                courtRecoveryEnabled = File.Exists(Path.Combine(Main.SavePath, "heaven-population-recovery.enabled"));
                courtPopulationUnlocked = shallowPopulation;
                if (!shallowPopulation)
                {
                    Main.hardMode = NPC.downedPlantBoss = true;
                    NPC.downedGolemBoss = false;
                }
                NetMessage.SendData(MessageID.WorldData);
                SpiritTideEnemies.InspectSpawnCandidate = (info, _) =>
                {
                    if (courtPopulationStarted && !courtPopulationDone && InPopulationBiome(info.Player))
                        courtCandidates++;
                };
                Report($"Loopback heaven population site court={courtNumber} x={point.X} y={point.Y} "
                    + $"size={Main.maxTilesX}x{Main.maxTilesY} difficulty={Main.GameMode} seed={Main.ActiveWorldFileData.SeedText}");
                if (shallowPopulation)
                    Report($"Loopback shallow population preHardmode={!Main.hardMode}");
            }
            else
            {
                if (!File.Exists(location)) return;
                string[] parts = File.ReadAllText(location).Split(',');
                if (parts.Length != 2 || !int.TryParse(parts[0], out int x) || !int.TryParse(parts[1], out int y))
                {
                    FailWipe("Invalid generated heaven court coordinates");
                    return;
                }
                courtPopulationFloor = new Point(x, y);
            }
        }

        Point floor = courtPopulationFloor.Value;
        if (local != null)
        {
            companionReturnPosition ??= local.Center;
            int column = floor.X + (local == owner ? -2 : 2);
            if (!shallowBatDodgeStarted || local != owner)
                PinCompanionPlayer(local, new Vector2(column * 16 + 8, floor.Y * 16 - local.height / 2f));
            if (!shallowContactArmed || shallowContactDone)
            {
                local.immune = true;
                local.immuneTime = Math.Max(2, local.immuneTime);
            }
            if (!courtPopulationReady && Main.sectionManager.TileLoaded(column, floor.Y)
                && Main.tile[column, floor.Y].HasTile
                && IsPopulationFloor(Main.tile[column, floor.Y].TileType) && InPopulationBiome(local))
            {
                courtPopulationReady = true;
                Report($"Loopback heaven population ready {role}");
            }
        }
        if (shallowContactMode && File.Exists(Path.Combine(shared, "shallow-contact-start.enabled")))
            CheckShallowContact(server, owner, peer, local, shared, floor);
        if (local != null && ++companionPositionFrames % 5 == 0)
            NetMessage.SendData(MessageID.PlayerControls, number: local.whoAmI);

        if (server && !courtPopulationDone
            && File.Exists(Path.Combine(Main.SavePath, "heaven-population-start.enabled"))
            && InPopulationBiome(owner) && InPopulationBiome(peer))
            SampleHeavenCourtPopulation(owner, peer);

        if (!File.Exists(Path.Combine(Main.SavePath, "heaven-population-finish.enabled"))) return;
        if (server)
        {
            if (shallowBatImpact && shallowBatWallPlaced)
                RemoveShallowAuditWall(ShallowBatWallX(floor), ShallowBatWallTop(floor));
            SpiritTideEnemies.InspectSpawnCandidate = null;
            Main.hardMode = courtPreviousHardmode;
            NPC.downedPlantBoss = courtPreviousPlantera;
            NPC.downedGolemBoss = courtPreviousGolem;
            NetMessage.SendData(MessageID.WorldData);
        }
        else
        {
            if (shallowPreviousLife is int originalLife)
            {
                local.statLife = originalLife;
                NetMessage.SendData(MessageID.PlayerLifeMana, number: local.whoAmI);
            }
            PinCompanionPlayer(local, companionReturnPosition.Value);
            NetMessage.SendData(MessageID.PlayerControls, number: local.whoAmI);
        }
        Report($"Loopback heaven population finished {role}");
        role = null;
    }

    private void SampleHeavenCourtPopulation(Player owner, Player peer)
    {
        courtPopulationStarted = true;
        Point floor = courtPopulationFloor.Value;
        int active = 0;
        NPC harvestTarget = null;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            ModNPC enemy = npc.ModNPC;
            int kind = PopulationEnemyKind(enemy);
            if (kind < 0
                || Math.Abs(npc.Center.X - floor.X * 16) > 100 * 16
                || Math.Abs(npc.Center.Y - floor.Y * 16) > 60 * 16) continue;
            active++;
            harvestTarget ??= npc;
            if (!courtSeenEnemies.Add(enemy)) continue;
            populationSightings[kind]++;
        }
        if (!courtPopulationUnlocked && active != 0)
        {
            FailWipe("A court enemy appeared during the pre-Golem population window");
            return;
        }
        courtPopulationSum += active;
        courtPeak = Math.Max(courtPeak, active);
        if (courtRecoverySampling)
            ReportCourtRecoveryRelief(owner, peer);
        if (courtHarvestSampling && courtPopulationTicks % CourtHarvestInterval == 0
            && harvestTarget != null && !HarvestCourtEnemy(harvestTarget, owner)) return;
        bool clearCapacity = courtRecoveryEnabled && courtPopulationUnlocked && !courtRecoverySampling
            && CourtReadersAtCapacity();
        int window = !courtPopulationUnlocked || courtRecoverySampling ? CourtBaselineTicks : CourtUnlockedTicks;
        if (++courtPopulationTicks < window && !clearCapacity) return;
        string phase = courtRecoverySampling ? "recovery"
            : courtHarvestSampling ? "harvest" : shallowPopulation ? "early" : courtPopulationUnlocked ? "unlocked" : "gated";
        ReportCourtSpawnPressure(phase);
        Report($"Loopback heaven population {phase} ticks={courtPopulationTicks} candidates={courtCandidates} "
            + $"{PopulationEnemyCounts(populationSightings)} peak={courtPeak} npcTicks={courtPopulationSum}");
        if (courtHarvestSampling)
        {
            string counts = shallowPopulation ? PopulationEnemyCounts(populationKills)
                : $"guardKills={populationKills[0]} puppetKills={populationKills[1]}";
            string materials = shallowPopulation ? $"gel={courtDecrees} stones={courtJade}"
                : $"decrees={courtDecrees} jade={courtJade} fragments={courtFragments}";
            Report($"Loopback heaven yield initial={courtHarvestInitial} {counts} {materials}");
            courtPopulationDone = true;
            return;
        }
        if (courtRecoverySampling)
        {
            courtPopulationDone = true;
            return;
        }
        if (courtPopulationUnlocked)
        {
            if (courtRecoveryEnabled)
            {
                if (!clearCapacity)
                {
                    FailWipe("Heaven court did not sustain the configured spawn-cap trigger");
                    return;
                }
                ClearCourtBystanders(floor);
                courtRecoverySampling = true;
                ResetPopulationWindow();
            }
            else if (courtHarvestEnabled)
            {
                courtHarvestInitial = active;
                courtHarvestSampling = true;
                ResetPopulationWindow();
            }
            else courtPopulationDone = true;
            return;
        }
        courtPopulationTicks = courtCandidates = 0;
        courtPopulationUnlocked = true;
        NPC.downedGolemBoss = true;
        NetMessage.SendData(MessageID.WorldData);
    }

    private void ResetPopulationWindow()
    {
        courtPopulationTicks = courtCandidates = courtPeak = courtPopulationSum = 0;
        Array.Clear(populationSightings);
    }

    private bool InPopulationBiome(Player player) => shallowPopulation
        ? player.InModBiome<ShallowSpiritVeinsBiome>() : player.InModBiome<FallenHeavenPalaceBiome>();

    private bool IsPopulationFloor(int type) => shallowPopulation
        ? type == ModContent.TileType<SpiritMossTile>() || type == ModContent.TileType<SpiritOreTile>()
        : type == ModContent.TileType<FallenHeavenJadeTile>();

    private int PopulationEnemyKind(ModNPC enemy) => shallowPopulation
        ? enemy switch { WanderingSpiritSlime => 0, ShatteredJadeWorm => 1, TalismanBat => 2, _ => -1 }
        : enemy switch { HeavenTabletGuard => 0, CelestialPuppet => 1, _ => -1 };

    private string PopulationEnemyCounts(int[] counts) => shallowPopulation
        ? $"slimes={counts[0]} worms={counts[1]} bats={counts[2]}" : $"guards={counts[0]} puppets={counts[1]}";

    private void ClearCourtBystanders(Point floor)
    {
        int cleared = 0;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (npc.friendly || npc.boss || npc.ModNPC is HeavenTabletGuard or CelestialPuppet
                || Math.Abs(npc.Center.X - floor.X * 16) > 100 * 16
                || Math.Abs(npc.Center.Y - floor.Y * 16) > 60 * 16) continue;
            npc.active = false;
            NetMessage.SendData(MessageID.SyncNPC, number: npc.whoAmI);
            cleared++;
        }
        if (cleared == 0)
        {
            FailWipe("Heaven court reached the cap without removable nearby bystanders");
            return;
        }
        Report($"Loopback heaven recovery cleared={cleared} cappedSamples={courtBothCappedSamples}");
    }

    private bool HarvestCourtEnemy(NPC npc, Player owner)
    {
        var before = CountCourtMaterials();
        int kind = PopulationEnemyKind(npc.ModNPC);
        npc.lastInteraction = owner.whoAmI;
        npc.playerInteraction[owner.whoAmI] = true;
        npc.StrikeNPC(new NPC.HitInfo { Damage = npc.life + 1, HitDirection = 1 });
        var after = CountCourtMaterials();
        int decrees = after.Decrees - before.Decrees;
        int jade = after.Jade - before.Jade;
        int fragments = after.Fragments - before.Fragments;
        bool invalidLoot = shallowPopulation
            ? decrees < (kind == 0 ? 1 : 0) || decrees > (kind == 0 ? 3 : kind == 1 ? 1 : 2)
                || jade < 0 || jade > (kind == 0 ? 1 : kind == 1 ? 2 : 0) || fragments != 0
            : decrees is < 0 or > 2 || jade is < 0 or > 2 || fragments is < 0 or > 2
                || (kind == 0 ? fragments != 0 : decrees != 0);
        if (npc.active || invalidLoot)
        {
            FailWipe($"Invalid native population harvest: kind={kind} active={npc.active} drops={decrees}/{jade}/{fragments}");
            return false;
        }
        NetMessage.SendData(MessageID.SyncNPC, number: npc.whoAmI);
        populationKills[kind]++;
        courtDecrees += decrees;
        courtJade += jade;
        courtFragments += fragments;
        return true;
    }

    private (int Decrees, int Jade, int Fragments) CountCourtMaterials()
    {
        int decree = shallowPopulation ? ModContent.ItemType<SpiritGel>() : ModContent.ItemType<BrokenDecreeItem>();
        int jade = shallowPopulation ? ModContent.ItemType<LowGradeSpiritStone>() : ModContent.ItemType<BrokenHeavenJade>();
        int fragment = shallowPopulation ? -1 : ModContent.ItemType<HeavenDaoFragment>();
        int decrees = 0, jades = 0, fragments = 0;
        foreach (Item item in Main.ActiveItems)
        {
            if (item.type == decree) decrees += item.stack;
            else if (item.type == jade) jades += item.stack;
            else if (item.type == fragment) fragments += item.stack;
        }
        return (decrees, jades, fragments);
    }
}
