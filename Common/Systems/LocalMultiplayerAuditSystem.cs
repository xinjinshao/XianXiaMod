using System;
using System.IO;
using System.Linq;
using XianXia.Content.Items.HandGenerated;
using XianXia.Content.NPCs.Bosses;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Common.Players;

namespace XianXia.Common.Systems;

// Only the loopback runner creates this layout and opts in on each process.
public sealed partial class LocalMultiplayerAuditSystem : ModSystem
{
    private string role;
    private int seeded;
    private int stable;
    private enum Phase { First, Departing, Replacement, Vacating, Return, Wipe, Rematch, Bags, Reload, Catalog, Bosses, CoreBagOpen, CoreRoute, CoreRouteReload, Progression, LateTrial, Ambient, Summons, Casts, Commissions, Ammo, Pills, Tide, MoonboneWalk, Companions }
    private Phase phase;
    private int wormTicks, matching, departureTicks;
    private bool matched;
    private bool awaitingCleanup;

    private static bool IsChild(NPC npc) => npc.ModNPC is ShatteredJadeWyrmMinion
        or ShatteredJadeWyrmMinionBody or ShatteredJadeWyrmMinionTail;

    private static bool CheckChildren(int expected, out string slots)
    {
        var family = Main.npc.Where(n => n.active && IsChild(n)).ToArray();
        var heads = family.Where(n => n.ModNPC is ShatteredJadeWyrmMinion).OrderBy(n => n.whoAmI).ToArray();
        slots = string.Join(",", heads.Select(n => n.whoAmI));
        if (heads.Length is < 2 or > 3 || family.Length != heads.Length * 6) return false;
        foreach (NPC head in heads)
        {
            if (head.target != expected || !((ShatteredJadeWyrmMinion)head.ModNPC).HasSummonTarget()) return false;
            var parts = family.Where(n => n.realLife == head.whoAmI && n != head).OrderBy(n => n.ai[2]).ToArray();
            if (parts.Length != 5 || parts[4].ModNPC is not ShatteredJadeWyrmMinionTail
                || parts.Take(4).Any(n => n.ModNPC is not ShatteredJadeWyrmMinionBody)
                || parts.Where((n, i) => n.ai[2] != i + 1 || n.target != expected
                    || !SegmentedWormAI.HasValidLinks(n, out NPC owner) || owner != head).Any()) return false;
        }
        return true;
    }

    private bool CheckChain(bool server, bool departed)
    {
        string name = phase == Phase.Departing ? "SpiritVeinWyrm" : "ThunderMarshJiao";
        int headType = Mod.Find<ModNPC>(name).Type;
        int body = Mod.Find<ModNPC>(name + "Body").Type;
        int tail = Mod.Find<ModNPC>(name + "Tail").Type;
        if (++wormTicks == 1 && server)
        {
            Player target = Main.player[1];
            int slot = NPC.NewNPC(target.GetSource_Misc("LoopbackWorm"), (int)target.Center.X + 1000,
                (int)target.Center.Y, headType, Target: 1);
            if (slot < Main.maxNPCs)
            {
                if (phase == Phase.Departing) Main.npc[slot].life = Main.npc[slot].lifeMax / 2 - 1;
                Main.npc[slot].netUpdate = true;
            }
        }
        NPC head = Main.npc.FirstOrDefault(n => n.active && n.type == headType);
        var chain = Main.npc.Where(n => n.active && (n.type == body || n.type == tail)).ToArray();
        int expected = departed ? 0 : 1;
        bool valid = head != null && head.target == expected && chain.Length == (phase == Phase.Departing ? 8 : 14)
            && chain.Count(n => n.type == tail) == 1
            && chain.All(n => n.target == expected && SegmentedWormAI.HasValidLinks(n, out NPC owner) && owner == head);
        string children = "";
        if (phase == Phase.Departing) valid &= CheckChildren(expected, out children);
        if (!departed && matched) return false;
        if (server && departed && matching >= 10)
            return File.Exists(Path.Combine(Main.SavePath, name + ".observed"));
        matching = valid ? matching + 1 : 0;
        if (wormTicks % 90 == 0)
            Report($"Loopback chain {role} {name} head={head?.whoAmI}/{head?.target} count={chain.Length} first={chain.FirstOrDefault()?.realLife}/{chain.FirstOrDefault()?.target}");
        if (matching == 10)
        {
            if (phase == Phase.Departing)
                Report($"Loopback children {role} target={expected} slots={children}");
            Report($"Loopback chain verified {role} {name} target={expected}");
            if (departed) return !server;
            matching = 0;
            matched = true;
        }
        if ((!matched && wormTicks >= 600) || (departed && ++departureTicks >= 600))
        {
            Report($"Loopback failure: missing {name} links on {role} departed={departed} head={head?.Center} player0={Main.player[0].Center} dead={Main.player[0].dead}");
            role = null;
        }
        return false;
    }

    public override void OnWorldLoad()
    {
        SpiritTideEnemies.InspectSpawnCandidate = null;
        SpiritTideEnemies.InspectSpawn = null;
        role = null;
        seeded = stable = wormTicks = matching = 0;
        matched = awaitingCleanup = jiao = false;
        departureTicks = 0;
        phase = Phase.First;
        string root = Path.TrimEndingDirectorySeparator(Main.SavePath);
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-xianxia-loopback") < 0
            || !File.Exists(Path.Combine(root, "loopback.enabled"))
            || Directory.GetParent(root)?.Name.StartsWith("dual-", StringComparison.Ordinal) != true) return;
        role = Path.GetFileName(root);
        string expectedMods = Path.Combine(root, "extra-mods.txt");
        if (File.Exists(expectedMods))
        {
            foreach (string name in File.ReadAllLines(expectedMods))
            {
                if (!ModLoader.TryGetMod(name, out var instance))
                {
                    FailWipe($"requested loopback mod {name} did not load");
                    return;
                }
                Report($"Loopback optional mod {name} version={instance.Version}");
            }
        }
        if (File.Exists(Path.Combine(root, "moonbone-walk.enabled")))
        {
            phase = Phase.MoonboneWalk;
            moonboneChestWalking = moonboneChestReached = moonboneChestClimbed = false;
            shallowMining = false;
            shallowMineReady = shallowMineStruck = false;
            shallowMineSettledTicks = 0;
            starRopeClimbing = false;
            starRopeReturning = starRopeReturnAttached = false;
            starRopeVisitingChest = starRopeChestVisited = false;
            starRopeExitDirection = 0;
            thunderDescending = thunderLanded = false;
            return;
        }
        if (File.Exists(Path.Combine(root, "tide.enabled")))
        {
            phase = Phase.Tide;
            tideStep = 0;
            return;
        }
        if (File.Exists(Path.Combine(root, "ammo.enabled")))
        {
            phase = Phase.Ammo;
            ammoStep = denialCount = worldGate = 0;
            paidShots.Clear();
            ammoInput = false;
            return;
        }
        if (File.Exists(Path.Combine(root, "pills.enabled")))
        {
            phase = Phase.Pills;
            livePillStep = 0;
            return;
        }
        if (File.Exists(Path.Combine(root, "companions.enabled")))
        {
            phase = Phase.Companions;
            companionSummonedPuppet = File.Exists(Path.Combine(root, "summoned-puppet.enabled"));
            companionSummonedShard = File.Exists(Path.Combine(root, "summoned-shard.enabled"));
            tabletPursuitWall = File.Exists(Path.Combine(root, "tablet-guard-pursuit-wall.enabled"));
            companionStep = File.Exists(Path.Combine(root, "heaven-population.enabled")) ? HeavenCourtPopulationStep
                : File.Exists(Path.Combine(root, "tablet-guard-spawn.enabled")) ? TabletGuardSpawnStep
                : File.Exists(Path.Combine(root, "tablet-guard-pursuit.enabled")) ? TabletGuardPursuitStep
                : File.Exists(Path.Combine(root, "tablet-guard-push.enabled")) ? TabletGuardPushStep
                : File.Exists(Path.Combine(root, "monument-placement.enabled")) ? MonumentPlacementStart
                : File.Exists(Path.Combine(root, "rare-lamp-visual.enabled")) ? RareLampVisualStart
                : File.Exists(Path.Combine(root, "rare-decoration-placement.enabled")) ? DecorationPlacementStart
                : File.Exists(Path.Combine(root, "saved-rare-pet.enabled")) ? SavedRarePetStep
                : File.Exists(Path.Combine(root, "rare-decorations-only.enabled")) ? CompanionDecorationStep
                : File.Exists(Path.Combine(root, "rare-pet-returning.enabled")) ? RarePetRejoined
                : File.Exists(Path.Combine(root, "rare-pets-only.enabled")) ? CompanionRarePetStep
                : File.Exists(Path.Combine(root, "rare-vanity-only.enabled")) ? CompanionRareVanityStep
                : File.Exists(Path.Combine(root, "rare-wings-only.enabled")) ? CompanionJiaoWingStep
                : File.Exists(Path.Combine(root, "cloud-bottle-jump-only.enabled")) ? CompanionCloudBottleJumpStep
                : File.Exists(Path.Combine(root, "cloud-bottle-only.enabled")) ? CompanionCloudBottleStep
                : File.Exists(Path.Combine(root, "summoned-soul-only.enabled")) ? CompanionSummonedSoulStep
                : File.Exists(Path.Combine(root, "cloudling-only.enabled")) ? CompanionCloudlingStep
                : File.Exists(Path.Combine(root, "garden-vine-only.enabled")) ? CompanionGardenVineStep
                : File.Exists(Path.Combine(root, "talisman-bat-only.enabled")) ? CompanionTalismanBatStep
                : File.Exists(Path.Combine(root, "jade-worm-only.enabled")) ? CompanionJadeWormStep
                : File.Exists(Path.Combine(root, "iron-shard-only.enabled")) ? CompanionIronShardStep
                : File.Exists(Path.Combine(root, "celestial-puppet-only.enabled")) ? CompanionCelestialPuppetStep
                : File.Exists(Path.Combine(root, "archive-soul-only.enabled")) ? CompanionArchiveSoulStep
                : File.Exists(Path.Combine(root, "archive-echo-only.enabled")) ? CompanionArchiveEchoStep
                : File.Exists(Path.Combine(root, "moonbone-only.enabled")) ? CompanionMoonboneStep
                : File.Exists(Path.Combine(root, "larva-only.enabled")) ? CompanionLarvaStep
                : File.Exists(Path.Combine(root, "cultivator-only.enabled")) ? CompanionCultivatorStep
                : role == "Reader0" && File.Exists(Path.Combine(root, "companion-reconnect.enabled")) ? 33 : 0;
            companionItems = new[]
            {
                new Item(ModContent.ItemType<SmallArtifactPendant>()),
                new Item(ModContent.ItemType<FurnaceAshSpiritContract>()),
                new Item(ModContent.ItemType<StarAbyssLarvaContract>()),
                new Item(ModContent.ItemType<NascentSoulCloneTalisman>()),
                new Item(ModContent.ItemType<CelestialPuppetToken>()),
                new Item(ModContent.ItemType<ArchivedImmortalSoulContract>())
            };
            companionObservations = companionStableFrames = 0;
            companionActionTaken = companionAccessoryEquipped = false;
            companionInput = companionInputApplied = companionManaChecked = companionDeniedMana = false;
            companionWorldProgress = -1;
            companionWorldDeniedFrames = 0;
            companionExpectWorldDenial = companionWorldDenialVerified = companionWorldDenialReported = false;
            companionExpectSlotDenial = companionSlotDenialVerified = companionMixedAccessory = false;
            companionPreviousItem = null;
            companionTargetSpawned = companionHitObserved = companionBurnObserved = companionPatrolObserved = false;
            companionWallConfirmed = companionWallRemoved = false;
            companionReturnPosition = null;
            companionPeerIdentity = -1;
            return;
        }
        if (File.Exists(Path.Combine(root, "commissions.enabled")))
        {
            phase = Phase.Commissions;
            commissionStep = 0;
            recoveryProbe = File.Exists(Path.Combine(root, "recovery.enabled"));
            recoveryReload = recoveryProbe && File.Exists(Path.Combine(root, "recover-loaded.enabled"));
            partialRecovery = recoveryProbe && File.Exists(Path.Combine(root, "recover-partial.enabled"));
            recoveryDrained = recoveryReload && File.Exists(Path.Combine(root, "recover-drained.enabled"));
            return;
        }
        if (File.Exists(Path.Combine(root, "casts.enabled")))
        {
            phase = Phase.Casts;
            castStep = castWarmup = frozenCooldown = 0;
            arrayCycles = File.Exists(Path.Combine(root, "arrays.enabled"));
            arrayExit = File.Exists(Path.Combine(root, "array-exit.enabled"));
            arrayHandoff = File.Exists(Path.Combine(root, "array-handoff.enabled"));
            watchingExit = false;
            arrayRange = arrayCycles && File.Exists(Path.Combine(root, "range.enabled"));
            castItems = Mod.GetContent<ModItem>().OfType<global::XianXia.Common.Items.CultivationWeaponItem>()
                .Where(item => !(arrayCycles || arrayExit || arrayHandoff) || item.DeploysArray)
                .OrderBy(item => item.Name, StringComparer.Ordinal).ToArray();
            if (arrayHandoff)
            {
                castItems = castItems.Skip(1).Append(castItems.First()).ToArray();
                castStep = role == "Reader2" ? 1 : File.Exists(Path.Combine(root, "return.enabled")) ? 2 : 0;
            }
            else if (arrayExit) castItems = castItems.Append(castItems.First()).ToArray();
            else if (arrayCycles) castItems = castItems.Concat(castItems).ToArray();
            else if (File.Exists(Path.Combine(root, "stress.enabled")))
                castItems = Enumerable.Repeat(castItems, 3).SelectMany(batch => batch).ToArray();
            return;
        }
        if (File.Exists(Path.Combine(root, "summons.enabled")))
        {
            phase = Phase.Summons;
            summonStep = cooldownSeen = 0;
            unlocked = File.Exists(Path.Combine(root, "unlocked.enabled"));
            lastSummon = unlocked && File.Exists(Path.Combine(root, "last-summon.enabled"));
            prepared = false;
            persistSummons = lastSummon && File.Exists(Path.Combine(root, "persist-summons.enabled"));
            reloadSummons = persistSummons && File.Exists(Path.Combine(root, "reload-summons.enabled"));
            return;
        }
        if (File.Exists(Path.Combine(root, "ambient.enabled")))
        {
            phase = Phase.Ambient;
            warningId = boltId = -1;
            return;
        }
        if (File.Exists(Path.Combine(root, "late-trial.enabled")))
        {
            phase = Phase.LateTrial;
            previousTrialTimer = lateIndex = 0;
            if (role == "Reader1" || File.Exists(Path.Combine(root, "focused-trial-tooltip.enabled"))
                || File.Exists(Path.Combine(root, "late-trial-token.enabled")))
                lateIndex = Array.FindIndex(LateStages, stage => File.Exists(Path.Combine(root, $"observe-{stage}.enabled")));
            if (lateIndex < 0) FailWipe("missing late trial stage");
            return;
        }
        if (File.Exists(Path.Combine(root, "progression.enabled")))
        {
            phase = Phase.Progression;
            progressionStep = cooldownSeen = 0;
            awaitingTrial = false;
            credited = false;
            return;
        }
        if (File.Exists(Path.Combine(root, "bosses.enabled")))
        {
            if (File.Exists(Path.Combine(root, "core-route-reload.enabled")))
            {
                phase = Phase.CoreRouteReload;
                return;
            }
            phase = Phase.Bosses;
            bossIndex = bossAttempt = 0;
            masterAudit = File.Exists(Path.Combine(root, "master.enabled"));
            coreBagAudit = File.Exists(Path.Combine(root, "core-bags.enabled"));
            if (Main.netMode == NetmodeID.Server)
            {
                // The empty server may sleep until a client joins. Set difficulty before the world handshake.
                if (masterAudit) Main.GameMode = GameModeID.Master;
                Report($"Loopback difficulty server master={Main.masterMode}");
            }
            handoff = File.Exists(Path.Combine(root, "handoff.enabled"));
            reconnect = File.Exists(Path.Combine(root, "reconnect.enabled"));
            returning = reconnect && File.Exists(Path.Combine(root, "watch.enabled"));
            if (returning && File.Exists(Path.Combine(root, "retry.enabled"))) bossAttempt = 1;
            released = credited = false;
            return;
        }
        if (File.Exists(Path.Combine(root, "catalog.enabled")))
        {
            phase = Phase.Catalog;
            catalogIndex = catalogTicks = 0;
            catalogSnapshot = null;
            return;
        }
        if (role == "Reader2") phase = Phase.Replacement;
        if (role == "Reader1" && File.Exists(Path.Combine(root, "return.enabled"))) phase = Phase.Return;
        if (role == "Reader1" && File.Exists(Path.Combine(root, "reload.enabled")))
        {
            jiao = true;
            lastNotice = noticeCount = deliveryCount = 0;
            phase = Phase.Reload;
        }
    }

    private void Report(string message)
    {
        Mod.Logger.Info(message);
        if (Main.dedServ) Console.WriteLine(message);
    }

    public override void PostUpdateEverything()
    {
        if (role == null || Main.worldName != "SummonProbe" || Main.netMode == NetmodeID.SinglePlayer) return;
        bool server = Main.netMode == NetmodeID.Server;
        if (server ? role != "server" : Main.gameMenu || Main.LocalPlayer.name != role) return;
        // Keep idle test characters alive during client startup and disconnect handoffs.
        if (!server && phase is Phase.First or Phase.Departing or Phase.Replacement or Phase.Vacating or Phase.Return)
        {
            Main.LocalPlayer.immune = true;
            Main.LocalPlayer.immuneTime = Math.Max(2, Main.LocalPlayer.immuneTime);
        }
        if (phase == Phase.MoonboneWalk)
        {
            if (File.Exists(Path.Combine(Main.SavePath, "thunder-shrine-land.enabled")))
                CheckThunderLanding(server);
            else if (File.Exists(Path.Combine(Main.SavePath, "star-rope.enabled")))
                CheckStarRope(server);
            else
                CheckMoonboneWalk(server);
            return;
        }
        if (phase == Phase.Tide)
        {
            CheckTide(server);
            return;
        }
        if (phase == Phase.Ammo)
        {
            CheckAmmo(server);
            return;
        }
        if (phase == Phase.Pills)
        {
            CheckLivePills(server);
            return;
        }
        if (phase == Phase.Companions)
        {
            CheckLiveCompanions(server);
            return;
        }
        if (phase == Phase.Commissions)
        {
            CheckCommissions(server);
            return;
        }
        if (phase == Phase.Casts)
        {
            CheckCasts(server);
            return;
        }
        if (phase == Phase.Summons)
        {
            CheckSummonItems(server);
            return;
        }
        if (phase == Phase.Ambient)
        {
            CheckAmbient(server);
            return;
        }
        if (phase == Phase.LateTrial)
        {
            CheckLateTrial(server);
            return;
        }
        if (phase == Phase.Progression)
        {
            CheckProgression(server);
            return;
        }
        if (phase == Phase.Bosses)
        {
            CheckBosses(server);
            return;
        }
        if (phase == Phase.Catalog)
        {
            if (!server) CheckCatalog();
            return;
        }
        if (phase == Phase.CoreBagOpen)
        {
            CheckCoreBagOpen();
            return;
        }
        if (phase == Phase.CoreRoute)
        {
            CheckCoreRoute(server);
            return;
        }
        if (phase == Phase.CoreRouteReload)
        {
            CheckCoreRouteReload(server);
            return;
        }
        if (phase == Phase.Reload)
        {
            CheckReload();
            return;
        }
        if (phase == Phase.Bags)
        {
            CheckBags();
            return;
        }
        if (phase == Phase.Rematch)
        {
            CheckRematch(server);
            return;
        }
        if (phase == Phase.Wipe)
        {
            CheckWipe(server);
            return;
        }
        if (awaitingCleanup)
        {
            bool remaining = Main.npc.Any(n => n.active && (IsChild(n)
                || n.ModNPC is SpiritVeinWyrm or SpiritVeinWyrmBody or SpiritVeinWyrmTail));
            stable = remaining ? 0 : stable + 1;
            if (stable < 10) return;
            Report($"Loopback family cleared {role}");
            awaitingCleanup = false;
            stable = 0;
        }
        if (phase is Phase.Departing or Phase.Vacating)
        {
            Player old = Main.player[1];
            if (++stable % 300 == 0)
                Report($"Loopback waiting {role} active={old.active} state={old.GetModPlayer<XianXiaPlayer>().CaptureSnapshot()}");
            if (!CheckChain(server, !old.active)) return;
            if (old.active) return;
            var previous = old.GetModPlayer<XianXiaPlayer>();
            if ((server && previous.NetworkInitialized) || previous.CaptureSnapshot() != default) return;
            if (server)
            {
                foreach (NPC npc in Main.ActiveNPCs)
                    if (npc.ModNPC is SpiritVeinWyrm or ThunderMarshJiao)
                        SegmentedWormAI.Deactivate(npc);
            }
            wormTicks = matching = departureTicks = 0;
            matched = false;
            awaitingCleanup = phase == Phase.Departing;
            phase = phase == Phase.Departing ? Phase.Replacement : Phase.Return;
            stable = 0;
            Report($"Loopback released {role} slot=1 next={phase}");
        }
        int seen = 0;
        foreach (Player player in Main.ActivePlayers)
        {
            int index = player.name switch { "Reader0" => 0, "Reader1" => 1, "Reader2" => 2, _ => -1 };
            if (index < 0 || player.whoAmI != (index == 0 ? 0 : 1)) continue;
            var state = player.GetModPlayer<XianXiaPlayer>();
            byte stage = (byte)(4 + index);
            ushort mask = (ushort)((1 << stage) - 8);
            int bit = 1 << index;
            if (server && phase == Phase.Return && index == 1 && !state.NetworkInitialized) continue;
            if (server && phase != Phase.Return && (seeded & bit) == 0)
            {
                if (!state.NetworkInitialized) continue;
                var imported = state.CaptureSnapshot();
                if (index == 2)
                {
                    if (imported.Stage != 0 || imported.ClearedStages != 0 || imported.Timer != 0
                        || imported.WardTimer != 0 || imported.SkillCooldown != 0 || imported.ArrayCooldown != 0
                        || imported.Weakness != 0 || imported.Revision != 0)
                    {
                        Report($"Loopback failure: stale replacement {imported}");
                        role = null;
                        return;
                    }
                    Report("Loopback clean import Reader2 slot=1");
                }
                state.ApplySnapshot(imported with
                {
                    Stage = stage, Discovered = true, Energy = 83 + index,
                    SkillCooldown = (ushort)(index == 1 ? 1200 : 0), ArrayCooldown = (ushort)(index == 1 ? 480 : 0),
                    Weakness = (ushort)(index == 1 ? 3600 : 0), WardTimer = (ushort)(index == 1 ? 180 : 0),
                    Revision = index == 1 ? 17u : 0u,
                    Timer = 0, Intensity = 0, TrialStage = 0, Kind = 0, ClearedStages = mask
                });
                state.SyncPlayer(-1, -1, false);
                seeded |= bit;
                Report($"Loopback seeded {player.name} slot={player.whoAmI}");
            }
            var actual = state.CaptureSnapshot();
            if (index == 2 && actual.Stage == 5 && actual.ClearedStages == 24)
            {
                Report($"Loopback failure: {role} saw Reader1 state on Reader2");
                role = null;
                return;
            }
            if (actual.Stage == stage && actual.ClearedStages == mask && actual.Discovered)
                seen |= bit;
        }
        stable = seen == (phase == Phase.Replacement ? 5 : 3) ? stable + 1 : 0;
        if (stable != 30) return;
        stable = 0;
        if (phase == Phase.First)
        {
            if (role == "Reader1")
            {
                var file = Main.ActivePlayerFileData;
                string expected = Path.Combine(Main.SavePath, "Players", "Reader1.plr");
                if (file.IsCloudSave || Path.GetFullPath(file.Path) != Path.GetFullPath(expected)
                    || file.Player != Main.LocalPlayer)
                {
                    Report("Loopback failure: unexpected character save path");
                    role = null;
                    return;
                }
                var savedState = Main.LocalPlayer.GetModPlayer<XianXiaPlayer>().CaptureSnapshot();
                if (savedState.WardTimer == 0 || savedState.Revision != 17)
                { FailWipe("missing pre-disconnect ward or revision"); return; }
                Player.SavePlayer(file);
                Report($"Loopback session saved skill={savedState.SkillCooldown} array={savedState.ArrayCooldown} weakness={savedState.Weakness} ward={savedState.WardTimer} revision={savedState.Revision}");
                Report("Loopback saved Reader1");
            }
            Report($"Loopback verified {role} Reader0=4/8 Reader1=5/24");
            phase = Phase.Departing;
        }
        else if (phase == Phase.Replacement)
        {
            if (Main.player[1].GetModPlayer<XianXiaPlayer>().CaptureSnapshot() is not
                { SkillCooldown: 0, ArrayCooldown: 0, Weakness: 0, WardTimer: 0, Revision: 0 })
            { FailWipe("replacement inherited timers"); return; }
            Report($"Loopback reused {role} Reader0=4/8 Reader2=6/56");
            phase = Phase.Vacating;
        }
        else
        {
            var restored = Main.player[1].GetModPlayer<XianXiaPlayer>().CaptureSnapshot();
            Report($"Loopback session restored {role} skill={restored.SkillCooldown} array={restored.ArrayCooldown} weakness={restored.Weakness} ward={restored.WardTimer} revision={restored.Revision}");
            Report($"Loopback returned {role} Reader0=4/8 Reader1=5/24");
            phase = Phase.Wipe;
            wormTicks = matching = 0;
            matched = false;
            deathSent = false;
        }
    }
}
