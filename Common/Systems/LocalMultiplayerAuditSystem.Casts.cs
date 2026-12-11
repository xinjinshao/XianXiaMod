using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.DataStructures;
using XianXia.Common.Items;
using XianXia.Common.Players;

namespace XianXia.Common.Systems;

// Scripted casts call Shoot directly. Window focus changes must not fire the held item.
public sealed class LoopbackCastInput : ModPlayer
{
    public override bool IsLoadingEnabled(Mod mod) =>
        System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-xianxia-loopback") >= 0
        && File.Exists(Path.Combine(Main.SavePath, "casts.enabled"));

    public override void SetControls()
    {
        if (Player.whoAmI != Main.myPlayer || Main.worldName != "SummonProbe") return;
        if (Player.controlUseItem || Player.controlUseTile)
            Mod.Logger.Info($"Loopback suppressed use input tick={Main.GameUpdateCount}");
        Player.controlUseItem = Player.controlUseTile = false;
    }
}

public sealed class LoopbackCastTrace : GlobalProjectile
{
    public override bool IsLoadingEnabled(Mod mod) =>
        System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-xianxia-loopback") >= 0
        && File.Exists(Path.Combine(Main.SavePath, "casts.enabled"));

    public override bool InstancePerEntity => true;
    private bool seen;
    private static void Trace(Projectile shot, string action) =>
        ModContent.GetInstance<LocalMultiplayerAuditSystem>().TraceCast(shot, action);

    public override void OnSpawn(Projectile shot, IEntitySource source) => Trace(shot, "spawn");
    public override void PostAI(Projectile shot)
    {
        if (seen) return;
        seen = true;
        Trace(shot, "ai");
    }
    public override void OnKill(Projectile shot, int timeLeft) => Trace(shot, "kill");
}

public sealed partial class LocalMultiplayerAuditSystem
{
    internal void TraceCast(Projectile shot, string action)
    {
        if (role == null || phase != Phase.Casts || shot.owner is not (0 or 1) ||
            shot.ModProjectile?.Mod != Mod) return;
        Report($"Loopback trace {role} step={castStep} event={action} owner={shot.owner} id={shot.identity} type={shot.type} tick={Main.GameUpdateCount} slot={shot.whoAmI} left={shot.timeLeft} pos={shot.Center}");
    }

    private CultivationWeaponItem[] castItems;
    private int castStep, castCost, castWarmup;
    private readonly int[] castIds = new int[2];
    private bool castPaid, arrayCycles, arrayRange, nearSeen;
    private Vector2 rangeOrigin;
    private readonly int[] fieldStart = new int[2], fieldEnd = new int[2];
    private int retryMask;
    private int deathSkill, deathWeakness, deadTicks;
    private bool arrayExit, arrayHandoff, watchingExit, exitRequested;
    private int BaseRevision(Player actor) => arrayHandoff && actor.whoAmI == 1 ? 0 : castStep;
    private int exitType, exitTick, clearedTick;
    private int frozenCooldown, aliveTicks;
    private bool retryReceived;

    private void CheckArrayRevival(bool server)
    {
        int owner = castStep % 2;
        var actor = Main.player[owner];
        var state = actor.GetModPlayer<XianXiaPlayer>();
        if (!actor.active || state.ResourceRevision != castStep + 1 ||
            Main.projectile.Any(p => p.active && p.owner == owner && p.type == exitType))
        { FailWipe($"array changed during respawn step={castStep}"); return; }
        if (actor.dead)
        {
            ++deadTicks;
            if (server && (state.activeSkillCooldown != System.Math.Max(0, deathSkill - deadTicks)
                || state.tribulationWeakness != deathWeakness || state.wardGuardTimer != 0))
            { FailWipe($"death clocks step={castStep} ticks={deadTicks} skill={state.activeSkillCooldown}/{deathSkill} weakness={state.tribulationWeakness}/{deathWeakness}"); return; }
            if (aliveTicks != 0) FailWipe($"unexpected second death step={castStep} alive={aliveTicks}");
            else if (server && state.arrayDeploymentCooldown != frozenCooldown)
                FailWipe($"array death cooldown step={castStep} frozen={frozenCooldown} now={state.arrayDeploymentCooldown}");
            return;
        }
        ++aliveTicks;
        if (aliveTicks == 30)
        {
            if (state.wardGuardTimer != 0 || deadTicks <= 0 || server &&
                (System.Math.Abs(deathWeakness - state.tribulationWeakness - aliveTicks) > 1 ||
                 System.Math.Abs(System.Math.Max(0, deathSkill - deadTicks - aliveTicks) - state.activeSkillCooldown) > 1))
            { FailWipe($"respawn clocks step={castStep}"); return; }
            Report($"Loopback clocks {role} step={castStep} dead={deadTicks} skill={deathSkill},{state.activeSkillCooldown} weak={deathWeakness},{state.tribulationWeakness} ward={state.wardGuardTimer}");
        }
        if (!server && Main.myPlayer == owner && aliveTicks == 30)
        {
            var held = actor.HeldItem;
            if (held.type != castItems[castStep].Type || state.arrayDeploymentCooldown <= 0 || held.ModItem.CanUseItem(actor))
            { FailWipe($"array respawn gate step={castStep}"); return; }
            held.ModItem.Shoot(actor, null, actor.Center, Vector2.UnitX, held.shoot, held.damage, held.knockBack);
        }
        if (server && state.WeaponShotCooldown > 0) retryReceived = true;
        if (aliveTicks > 520) { FailWipe($"array respawn timeout step={castStep}"); return; }
        if (state.arrayDeploymentCooldown != 0) return;
        if (server && (!retryReceived || System.Math.Abs(aliveTicks - frozenCooldown) > 1))
        { FailWipe($"array respawn recovery step={castStep} frozen={frozenCooldown} elapsed={aliveTicks} retry={retryReceived}"); return; }
        Report($"Loopback recovered {role} step={castStep} owner={owner} frozen={frozenCooldown} elapsed={aliveTicks}");
        frozenCooldown = 0;
        ++castStep;
    }

    private static void HoldArrayParticipant(bool server)
    {
        if (!server && !Main.LocalPlayer.dead)
        {
            var local = Main.LocalPlayer;
            local.Center = new Vector2((Main.spawnTileX + Main.myPlayer * 5) * 16, (Main.spawnTileY - 24) * 16);
            local.velocity = Vector2.Zero;
            local.fallStart = Main.spawnTileY - 24;
            local.immune = true;
            local.immuneTime = 2;
        }
    }

    private void CheckArrayExit(bool server)
    {
        bool disconnect = arrayHandoff || castStep == 3;
        int owner = arrayHandoff ? 1 : castStep % 2;
        var actor = Main.player[owner];
        if (!disconnect && !server && Main.myPlayer == owner && !exitRequested &&
            File.Exists(Path.Combine(Main.SavePath, $"death-{castStep}.enabled")))
        {
            exitRequested = true;
            actor.KillMe(PlayerDeathReason.ByCustomReason(Terraria.Localization.NetworkText.FromLiteral("Loopback array")), 9999, 0);
        }
        ++stable;
        if ((disconnect ? !actor.active : actor.active && actor.dead) && exitTick == 0) exitTick = stable;
        int mask = 0;
        foreach (var shot in Main.ActiveProjectiles)
        {
            if (shot.type != exitType || shot.owner is not (0 or 1)) continue;
            if (shot.identity != castIds[shot.owner] || (mask & (1 << shot.owner)) != 0)
            { FailWipe("replacement array during departure"); return; }
            mask |= 1 << shot.owner;
        }
        int other = 1 - owner;
        if ((mask & (1 << other)) == 0 || !Main.player[other].active || Main.player[other].dead ||
            Main.player[other].GetModPlayer<XianXiaPlayer>().ResourceRevision != castStep + 1)
        { FailWipe($"surviving array lost step={castStep} tick={stable}"); return; }
        if ((mask & (1 << owner)) == 0)
        {
            if (clearedTick == 0) clearedTick = stable;
        }
        else if (clearedTick != 0) { FailWipe("departed array returned"); return; }
        if (stable > 210 || exitTick != 0 && stable - exitTick > 15 && clearedTick == 0)
        { FailWipe($"array exit timeout step={castStep} exit={exitTick} clear={clearedTick}"); return; }
        if (exitTick == 0 || clearedTick == 0 || stable - System.Math.Max(exitTick, clearedTick) < 45) return;
        Report($"Loopback departure {role} step={castStep} owner={owner} disconnect={disconnect} delta={clearedTick-exitTick} survivor={castIds[other]}");
        watchingExit = matched = false;
        stable = wormTicks = 0;
        if (!disconnect)
        {
            var state = actor.GetModPlayer<XianXiaPlayer>();
            deathSkill = state.activeSkillCooldown;
            deathWeakness = state.tribulationWeakness;
            deadTicks = 0;
            if (deathSkill <= 0 || deathWeakness <= 0 || state.wardGuardTimer != 0)
            { FailWipe($"invalid death baseline {role} {deathSkill}/{deathWeakness}/{state.wardGuardTimer}"); return; }
            frozenCooldown = state.arrayDeploymentCooldown;
            aliveTicks = 0;
            retryReceived = false;
            if (!actor.dead || frozenCooldown is <= 0 or >= 480) FailWipe($"missing frozen cooldown step={castStep}");
            return;
        }
        if (arrayHandoff) castWarmup = 0;
        if (++castStep == castItems.Length) role = null;
    }

    private bool ArrayCycleComplete(bool server, CultivationWeaponItem sample, int active)
    {
        int lifetime = sample.Name == "ThunderTalismanArrayPlate" ? 240 : 300;
        for (int i = 0; i < 2; i++)
        {
            if ((active & (1 << i)) != 0)
            {
                if (fieldStart[i] == 0) fieldStart[i] = stable;
                if (arrayRange && server && i == castStep % 2 &&
                    Vector2.Distance(Main.player[i].Center, rangeOrigin) is >= 1400 and <= 1600)
                    nearSeen = true;
                if (fieldEnd[i] != 0) { FailWipe($"array reappeared {sample.Name}"); return false; }
            }
            else if (fieldStart[i] != 0 && fieldEnd[i] == 0)
            {
                fieldEnd[i] = stable;
                int elapsed = stable - fieldStart[i];
                if (arrayRange && i == castStep % 2)
                {
                    float distance = Vector2.Distance(Main.player[i].Center, rangeOrigin);
                    if (elapsed is < 95 or > 145 || server && (!nearSeen || !(distance > 1600)))
                    {
                        FailWipe($"array range {sample.Name} owner={i} ticks={elapsed} near={nearSeen} distance={distance}");
                        return false;
                    }
                    if (server) Report($"Loopback range step={castStep} owner={i} distance={(int)distance}");
                }
                else if (System.Math.Abs(elapsed - lifetime) > (server ? 1 : 10))
                {
                    FailWipe($"array lifetime {sample.Name} owner={i} ticks={elapsed}");
                    return false;
                }
            }
        }
        if (stable == 60 && !server)
        {
            if (active != 3) { FailWipe($"missing array before removal probe {sample.Name}"); return false; }
            NetMessage.SendData(MessageID.KillProjectile, -1, -1, null, castIds[Main.myPlayer], Main.myPlayer);
            Report($"Loopback removal probe {role} step={castStep} id={castIds[Main.myPlayer]}");
        }
        if (stable == 350 && !server)
        {
            var actor = Main.LocalPlayer;
            var held = actor.HeldItem;
            var other = new Item(castItems[(castStep + 1) % 3].Type);
            if (active != 0 || actor.GetModPlayer<XianXiaPlayer>().arrayDeploymentCooldown <= 0
                || held.ModItem.CanUseItem(actor) || other.ModItem.CanUseItem(actor))
            {
                FailWipe($"array cooldown gate {sample.Name}");
                return false;
            }
            // Bypass the client gate to exercise rejection after expiry on the authority.
            held.ModItem.Shoot(actor, null, actor.Center, Vector2.UnitX, held.shoot, held.damage, held.knockBack);
        }
        if (server && stable >= 320)
            for (int i = 0; i < 2; i++)
                if (Main.player[i].GetModPlayer<XianXiaPlayer>().WeaponShotCooldown > 0) retryMask |= 1 << i;
        if (stable < 450 || fieldEnd.Any(t => t == 0) || server && retryMask != 3) return false;
        if (Main.player.Take(2).Any(p => p.GetModPlayer<XianXiaPlayer>().arrayDeploymentCooldown != 0)) return false;
        if (server && System.Math.Abs(stable - fieldStart.Max() - 480) > 1)
        {
            FailWipe($"array recovery {sample.Name} ticks={stable - fieldStart.Max()}");
            return false;
        }
        if (server)
        {
            foreach (var actor in Main.player.Take(2))
            {
                var state = actor.GetModPlayer<XianXiaPlayer>();
                var before = state.CaptureSnapshot();
                var item = actor.HeldItem;
                if (state.WeaponShotCooldown != 0 || !item.ModItem.CanUseItem(actor))
                { FailWipe($"array replay precondition {sample.Name}"); return false; }
                using var stream = new MemoryStream();
                using var writer = new BinaryWriter(stream);
                writer.Write(WeaponShotTransactions.ArrayRequest);
                writer.Write((byte)actor.selectedItem);
                writer.Write(item.type);
                writer.Write(actor.Center.X);
                writer.Write(actor.Center.Y);
                writer.Write((uint)castStep);
                stream.Position = 0;
                using var reader = new BinaryReader(stream);
                Mod.HandlePacket(reader, actor.whoAmI);
                if (stream.Position != stream.Length || state.CaptureSnapshot() != before || state.WeaponShotCooldown != 0 ||
                    Main.projectile.Any(p => p.active && p.owner == actor.whoAmI && p.type == item.shoot))
                { FailWipe($"stale array replay {sample.Name}"); return false; }
            }
            Report($"Loopback replay rejected step={castStep} owners=2");
        }
        return true;
    }

    private void CheckCasts(bool server)
    {
        if (watchingExit || frozenCooldown != 0) HoldArrayParticipant(server);
        if (watchingExit) { CheckArrayExit(server); return; }
        if (frozenCooldown != 0) { CheckArrayRevival(server); return; }
        if (Main.player.Take(2).Any(p => !p.active || p.dead ||
            server && !p.GetModPlayer<XianXiaPlayer>().NetworkInitialized)) return;
        if (!server)
        {
            var local = Main.LocalPlayer;
            local.Center = new Vector2((Main.spawnTileX + Main.myPlayer * 5) * 16, (Main.spawnTileY - 24) * 16);
            if (arrayRange && Main.myPlayer == castStep % 2 && stable is >= 60 and < 180)
                local.Center -= Vector2.UnitY * (stable < 120 ? 1450 : 1800);
            local.velocity = Vector2.Zero;
            local.fallStart = Main.spawnTileY - 24;
            if (wormTicks % 5 == 0)
                NetMessage.SendData(MessageID.PlayerControls, number: Main.myPlayer);
            Main.LocalPlayer.immune = true;
            Main.LocalPlayer.immuneTime = 2;
        }
        // Wait for all three game loops to advance after the second player joins.
        if (castWarmup < 180)
        {
            if (++castWarmup == 180)
            {
                if (arrayHandoff)
                {
                    var peer = Main.player[1];
                    var state = peer.GetModPlayer<XianXiaPlayer>();
                    var types = castItems.Select(item => new Item(item.Type).shoot).ToHashSet();
                    if (types.Count != castItems.Length || types.Any(t => t <= 0 || t >= ProjectileLoader.ProjectileCount))
                    { FailWipe("invalid handoff field types"); return; }
                    bool stale = false;
                    foreach (var shot in Main.ActiveProjectiles)
                        if (shot.owner == 1 && types.Contains(shot.type)) stale = true;
                    if (peer.name != (castStep == 1 ? "Reader2" : "Reader1") || stale ||
                        state.ResourceRevision != 0 || state.arrayDeploymentCooldown != 0 ||
                        Main.player[0].GetModPlayer<XianXiaPlayer>().ResourceRevision != castStep)
                    {
                        FailWipe($"array handoff step={castStep} peer={peer.name} stale={stale} cd={state.arrayDeploymentCooldown} {CastStatus()}");
                        return;
                    }
                    Report($"Loopback clean array {role} step={castStep} slot=1 peer={peer.name}");
                }
                else Report($"Loopback cast ready {role}");
            }
            return;
        }
        // Capture unexpected payments before the next setup overwrites energy and cooldown.
        if (Main.player.Take(2).Any(p => p.GetModPlayer<XianXiaPlayer>().ResourceRevision > BaseRevision(p) + (matched ? 1 : 0)))
        {
            FailWipe($"cast revision step={castStep} matched={matched} tick={stable} {CastStatus()}");
            return;
        }
        if (!File.Exists(Path.Combine(Main.SavePath, $"equip-{castStep}.enabled"))) return;
        var sample = castItems[castStep];
        if (++wormTicks == 1)
        {
            castIds[0] = castIds[1] = -1;
            castPaid = false;
            retryMask = 0;
            nearSeen = false;
            System.Array.Clear(fieldStart);
            System.Array.Clear(fieldEnd);
            if (server)
            {
                if (castStep == 0)
                {
                    int x = Main.spawnTileX - 24, y = Main.spawnTileY - 48;
                    for (int i = x; i < x + 54; i++)
                        for (int j = y; j < y + 44; j++)
                            Main.tile[i, j].ClearEverything();
                    NetMessage.SendTileSquare(-1, x, y, 54, 44);
                    Main.hardMode = NPC.downedPlantBoss = NPC.downedGolemBoss = NPC.downedMoonlord = true;
                    NetMessage.SendData(MessageID.WorldData);
                }
                if (!arrayCycles || castStep == 0)
                foreach (var actor in Main.player.Take(2))
                {
                    var state = actor.GetModPlayer<XianXiaPlayer>();
                    state.ApplySnapshot(state.CaptureSnapshot() with { Stage = 8, Discovered = true,
                        ClearedStages = 504, Energy = 530, ArrayCooldown = 0 });
                    state.SyncPlayer(-1, -1, false);
                }
            }
            else
            {
                var actor = Main.LocalPlayer;
                var file = Main.ActivePlayerFileData;
                if (file.IsCloudSave || file.Player != actor || Path.GetFullPath(file.Path) !=
                    Path.GetFullPath(Path.Combine(Main.SavePath, "Players", role + ".plr")))
                {
                    FailWipe("unexpected cast character");
                    return;
                }
                actor.selectedItem = 0;
                actor.inventory[0] = new Item(sample.Type);
                NetMessage.SendData(MessageID.SyncEquipment, -1, -1, null, actor.whoAmI, 0);
                NetMessage.SendData(MessageID.PlayerControls, -1, -1, null, actor.whoAmI);
            }
        }
        if (!matched)
        {
            bool ready = Main.player.Take(2).All(p => p.HeldItem.type == sample.Type &&
                p.GetModPlayer<XianXiaPlayer>().ResourceRevision == BaseRevision(p) &&
                p.GetModPlayer<XianXiaPlayer>().spiritualEnergy == 530 &&
                p.GetModPlayer<XianXiaPlayer>().WeaponShotCooldown == 0);
            if (!ready || wormTicks < 20)
            {
                if (wormTicks > 420) FailWipe($"cast setup {sample.Name} {CastStatus()}");
                return;
            }
            matched = true;
            Report($"Loopback equipped {role} step={castStep} ready");
        }
        if (!File.Exists(Path.Combine(Main.SavePath, $"fire-{castStep}.enabled"))) return;
        if (++stable == 1 && !server)
        {
            var actor = Main.LocalPlayer;
            var held = actor.HeldItem;
            var weapon = (CultivationWeaponItem)held.ModItem;
            castCost = actor.GetModPlayer<XianXiaPlayer>().GetSpiritualEnergyCost(weapon.GetSpiritCost(actor));
            if (!weapon.CanUseItem(actor)) { FailWipe($"local cast gate {sample.Name}"); return; }
            for (int i = 0; i < 2; i++)
                weapon.Shoot(actor, null, actor.Center, Vector2.UnitX, held.shoot, held.damage, held.knockBack);
        }
        int active = 0;
        foreach (var shot in Main.ActiveProjectiles)
        {
            if (shot.owner is not (0 or 1) || shot.type != Main.player[shot.owner].HeldItem.shoot) continue;
            active |= 1 << shot.owner;
            if (arrayRange && shot.owner == castStep % 2 && castIds[shot.owner] < 0)
                rangeOrigin = shot.Center;
            if (castIds[shot.owner] >= 0 && castIds[shot.owner] != shot.identity)
            {
                FailWipe($"duplicate cast {sample.Name}");
                return;
            }
            if (castIds[shot.owner] < 0)
                Report($"Loopback observed {role} {sample.Name} owner={shot.owner} pos={shot.Center} step={castStep} id={shot.identity} type={shot.type} tick={Main.GameUpdateCount}");
            castIds[shot.owner] = shot.identity;
        }
        if (!server)
        {
            var state = Main.LocalPlayer.GetModPlayer<XianXiaPlayer>();
            if (state.ResourceRevision == BaseRevision(Main.LocalPlayer) + 1 && state.spiritualEnergy == 530 - castCost
                && (state.arrayDeploymentCooldown > 0) == sample.DeploysArray) castPaid = true;
        }
        bool done = castIds.All(id => id >= 0) && (server || castPaid)
            && Main.player.Take(2).All(p => p.GetModPlayer<XianXiaPlayer>().ResourceRevision == BaseRevision(p) + 1);
        if (arrayCycles)
        {
            if (stable > 570) { FailWipe($"array timeout {sample.Name} paid={castPaid} retries={retryMask} {CastStatus()}"); return; }
            if (!ArrayCycleComplete(server, sample, active) || !done) return;
            Report($"Loopback field {role} step={castStep} lifetime={fieldEnd[0]-fieldStart[0]},{fieldEnd[1]-fieldStart[1]} cooldown={stable-fieldStart.Max()}");
        }
        if (done && stable >= 45)
        {
            if (server && arrayExit && castStep < 3)
            {
                var ownerState = Main.player[castStep % 2].GetModPlayer<XianXiaPlayer>();
                ownerState.activeSkillCooldown = 1200;
                ownerState.wardGuardTimer = 180;
                ownerState.tribulationWeakness = 1800;
                ownerState.SyncPlayer(-1, -1, false);
            }
            Report($"Loopback cast {role} step={castStep} item={sample.Name} ids={castIds[0]},{castIds[1]} cost={castCost} array={sample.DeploysArray}");
            if (arrayExit || arrayHandoff && castStep < 2)
            {
                exitType = Main.player[0].HeldItem.shoot;
                exitTick = clearedTick = 0;
                exitRequested = false;
                watchingExit = true;
                return;
            }
            if (++castStep == castItems.Length) role = null;
            stable = wormTicks = 0;
            matched = false;
        }
        else if (stable > 180) FailWipe($"cast {sample.Name} ids={castIds[0]},{castIds[1]} cost={castCost} paid={castPaid} {CastStatus()}");
    }

    private static string CastStatus() => string.Join(" ", Main.player.Take(2).Select(p =>
        $"{p.HeldItem.ModItem?.Name}:{p.HeldItem.shoot}@{p.Center}/{p.GetModPlayer<XianXiaPlayer>().spiritualEnergy}/{p.GetModPlayer<XianXiaPlayer>().ResourceRevision}"));
}
