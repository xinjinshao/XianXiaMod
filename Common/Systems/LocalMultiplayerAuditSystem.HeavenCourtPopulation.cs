using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Content.Biomes;
using XianXia.Content.NPCs.Enemies;
using XianXia.Content.Tiles;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private const int HeavenCourtPopulationStep = 214;
    private const int CourtBaselineTicks = 3600, CourtUnlockedTicks = 7200;
    private Point? courtPopulationFloor;
    private bool courtPopulationReady, courtPopulationStarted, courtPopulationUnlocked, courtPopulationDone;
    private bool courtPreviousHardmode, courtPreviousPlantera, courtPreviousGolem;
    private int courtPopulationTicks, courtCandidates, courtGuards, courtPuppets, courtPeak, courtPopulationSum;
    private readonly HashSet<ModNPC> courtSeenEnemies = new();

    private void CheckHeavenCourtPopulation(bool server, Player owner, Player peer, Player local)
    {
        if (!owner.active || owner.dead || !peer.active || peer.dead) return;
        string shared = Directory.GetParent(Path.TrimEndingDirectorySeparator(Main.SavePath)).FullName;
        string location = Path.Combine(shared, "heaven-court-population.txt");
        if (courtPopulationFloor == null)
        {
            if (server)
            {
                var courts = ModContent.GetInstance<FallenHeavenCourtSystem>().Connectors;
                if (courts.Count == 0)
                {
                    FailWipe("Natural population fixture needs a connected generated heaven court");
                    return;
                }
                Rectangle area = courts.Keys.OrderBy(court => court.X).ThenBy(court => court.Y).First();
                courtPopulationFloor = new Point(area.Center.X + 4, area.Bottom - FallenHeavenCourtSystem.FloorDepth);
                Point point = courtPopulationFloor.Value;
                File.WriteAllText(location + ".tmp", $"{point.X},{point.Y}");
                File.Move(location + ".tmp", location, true);
                courtPreviousHardmode = Main.hardMode;
                courtPreviousPlantera = NPC.downedPlantBoss;
                courtPreviousGolem = NPC.downedGolemBoss;
                Main.hardMode = NPC.downedPlantBoss = true;
                NPC.downedGolemBoss = false;
                NetMessage.SendData(MessageID.WorldData);
                SpiritTideEnemies.InspectSpawnCandidate = (info, _) =>
                {
                    if (courtPopulationStarted && !courtPopulationDone && info.Player.InModBiome<FallenHeavenPalaceBiome>())
                        courtCandidates++;
                };
                Report($"Loopback heaven population site x={point.X} y={point.Y}");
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
            PinCompanionPlayer(local, new Vector2(column * 16 + 8, floor.Y * 16 - local.height / 2f));
            local.immune = true;
            local.immuneTime = Math.Max(2, local.immuneTime);
            if (++companionPositionFrames % 5 == 0)
                NetMessage.SendData(MessageID.PlayerControls, number: local.whoAmI);
            if (!courtPopulationReady && Main.sectionManager.TileLoaded(column, floor.Y)
                && Main.tile[column, floor.Y].HasTile
                && Main.tile[column, floor.Y].TileType == ModContent.TileType<FallenHeavenJadeTile>()
                && local.InModBiome<FallenHeavenPalaceBiome>())
            {
                courtPopulationReady = true;
                Report($"Loopback heaven population ready {role}");
            }
        }

        if (server && !courtPopulationDone
            && File.Exists(Path.Combine(Main.SavePath, "heaven-population-start.enabled"))
            && owner.InModBiome<FallenHeavenPalaceBiome>() && peer.InModBiome<FallenHeavenPalaceBiome>())
            SampleHeavenCourtPopulation();

        if (!File.Exists(Path.Combine(Main.SavePath, "heaven-population-finish.enabled"))) return;
        if (server)
        {
            SpiritTideEnemies.InspectSpawnCandidate = null;
            Main.hardMode = courtPreviousHardmode;
            NPC.downedPlantBoss = courtPreviousPlantera;
            NPC.downedGolemBoss = courtPreviousGolem;
            NetMessage.SendData(MessageID.WorldData);
        }
        else
        {
            PinCompanionPlayer(local, companionReturnPosition.Value);
            NetMessage.SendData(MessageID.PlayerControls, number: local.whoAmI);
        }
        Report($"Loopback heaven population finished {role}");
        role = null;
    }

    private void SampleHeavenCourtPopulation()
    {
        courtPopulationStarted = true;
        Point floor = courtPopulationFloor.Value;
        int active = 0;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            ModNPC enemy = npc.ModNPC;
            if (enemy is not (HeavenTabletGuard or CelestialPuppet)
                || Math.Abs(npc.Center.X - floor.X * 16) > 100 * 16
                || Math.Abs(npc.Center.Y - floor.Y * 16) > 60 * 16) continue;
            active++;
            if (!courtSeenEnemies.Add(enemy)) continue;
            if (enemy is HeavenTabletGuard) courtGuards++;
            else courtPuppets++;
        }
        if (!courtPopulationUnlocked && active != 0)
        {
            FailWipe("A court enemy appeared during the pre-Golem population window");
            return;
        }
        courtPopulationSum += active;
        courtPeak = Math.Max(courtPeak, active);
        if (++courtPopulationTicks < (courtPopulationUnlocked ? CourtUnlockedTicks : CourtBaselineTicks)) return;
        string phase = courtPopulationUnlocked ? "unlocked" : "gated";
        Report($"Loopback heaven population {phase} ticks={courtPopulationTicks} candidates={courtCandidates} "
            + $"guards={courtGuards} puppets={courtPuppets} peak={courtPeak} npcTicks={courtPopulationSum}");
        if (courtPopulationUnlocked)
        {
            courtPopulationDone = true;
            return;
        }
        courtPopulationTicks = courtCandidates = 0;
        courtPopulationUnlocked = true;
        NPC.downedGolemBoss = true;
        NetMessage.SendData(MessageID.WorldData);
    }
}
