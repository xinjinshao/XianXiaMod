using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Content.NPCs.Bosses;
using XianXia.Content.Projectiles;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private int slamWaveIdentity = -1, slamWarningFrames, slamHitDamage, slamObservedDamage;
    private bool slamArenaReady, slamBossSpawned, slamClientReady, slamWallVerified, slamWallRemoved;
    private bool slamWarningHeld;
    private bool slamSourceRemoved, slamCancellationObserved;
    private int slamSourceSlot = -1;
    private long slamSourceEncounter;
    private bool FurnaceSlamBreach => File.Exists(Path.Combine(Main.SavePath, "furnace-slam-breach.enabled"));
    private bool FurnaceSlamMine => File.Exists(Path.Combine(Main.SavePath, "furnace-slam-mine.enabled"));
    private bool FurnaceSlamLate => File.Exists(Path.Combine(Main.SavePath, "furnace-slam-late.enabled"));
    private bool FurnaceSlamCancel => File.Exists(Path.Combine(Main.SavePath, "furnace-slam-cancel.enabled"));

    private void CheckFurnaceSlam(bool server)
    {
        bool late = FurnaceSlamLate;
        bool cancel = FurnaceSlamCancel;
        bool reuse = File.Exists(Path.Combine(Main.SavePath, "furnace-slam-reuse.enabled"));
        if (!Main.player[0].active || Main.player[0].dead
            || (!late || role == "Reader1") && (!Main.player[1].active || Main.player[1].dead)) return;
        bool wall = File.Exists(Path.Combine(Main.SavePath, "furnace-slam-wall.enabled"));
        bool mine = FurnaceSlamMine;
        int x = Main.spawnTileX + 20, y = Main.spawnTileY - 14;
        Vector2 anchor = new(x * 16 + 8, y * 16 + 8);
        if (server && !slamArenaReady)
        {
            for (int dx = -18; dx <= 18; dx++)
                for (int dy = -7; dy <= 7; dy++)
                    Main.tile[x + dx, y + dy].ClearEverything();
            if (wall)
                for (int dy = -4; dy <= 4; dy++)
                    Main.tile[x - 3, y + dy].ResetToType(TileID.Stone);
            NetMessage.SendTileSquare(-1, x - 18, y - 7, 37, 15);
            slamArenaReady = true;
        }
        if (!server)
        {
            Player player = Main.LocalPlayer;
            float offset = late ? (role == "Reader1" ? 95 : 180) : role == "Reader0" ? 95 : wall ? -95 : 180;
            if (cancel)
                offset = (role == "Reader0" ? 1 : -1) * (slamCancellationObserved ? 95 : 180);
            player.Center = anchor + new Vector2(offset, 0);
            player.velocity = Vector2.Zero;
            if (late && role == "Reader0")
            {
                // The delayed client is only a synchronization witness in this scenario.
                player.immune = true;
                player.immuneTime = System.Math.Max(2, player.immuneTime);
            }
            if (++stable % 10 == 0)
                NetMessage.SendData(MessageID.PlayerControls, number: Main.myPlayer);
            if (stable == 30)
            {
                player.ConsumedLifeCrystals = 15;
                player.statLife = 400;
                slamClientReady = true;
                Report($"Loopback furnace slam ready {role}");
            }
            if (!slamClientReady) return;
        }
        if (server && !slamBossSpawned)
        {
            if (!File.Exists(Path.Combine(Main.SavePath, "start-furnace-slam.enabled"))) return;
            Player target = Main.player[0];
            int slot = NPC.NewNPC(target.GetSource_Misc("LoopbackFurnaceSlam"), (int)anchor.X, (int)anchor.Y,
                ModContent.NPCType<BlackFurnaceIronGolem>(), Target: 0);
            if (slot >= Main.maxNPCs) { FailWipe("furnace slam boss spawn"); return; }
            NPC boss = Main.npc[slot];
            boss.Center = anchor;
            boss.life = boss.lifeMax / 2;
            boss.ai[2] = 209f;
            boss.netUpdate = true;
            slamBossSpawned = true;
        }
        NPC parent = Main.npc.FirstOrDefault(npc => npc.active && npc.ModNPC is BlackFurnaceIronGolem);
        if (parent != null && parent.ai[2] < 0f && parent.ai[2] >= -BlackFurnaceIronGolem.SlamWarningTicks)
        {
            if (++slamWarningFrames == 1 && late)
                Report($"Loopback furnace slam warning {role} slot={parent.whoAmI} x={(int)parent.ai[0]} y={(int)parent.ai[3]}");
            if (server && late && parent.ai[2] <= -18f
                && !File.Exists(Path.Combine(Main.SavePath, "release-furnace-slam.enabled")))
            {
                // The fixture holds an already-active warning while a fresh client loads the world.
                parent.ai[2] = -18f;
                if (!slamWarningHeld)
                {
                    slamWarningHeld = true;
                    parent.netUpdate = true;
                    Report("Loopback furnace slam warning held server");
                }
            }
        }
        Projectile wave = Main.projectile.FirstOrDefault(projectile => projectile.active && projectile.ModProjectile is FurnaceSlamWaveProjectile);
        if (wave != null)
        {
            if (server && FurnaceSlamBreach && !mine && !slamWallRemoved && wave.timeLeft <= 17)
            {
                for (int dy = -4; dy <= 4; dy++)
                    WorldGen.KillTile(x - 3, y + dy, noItem: true);
                NetMessage.SendTileSquare(-1, x - 3, y - 4, 1, 9);
                slamWallRemoved = true;
                Report($"Loopback furnace slam wall removed server id={wave.identity}");
            }
            if (slamWaveIdentity == -1)
            {
                if (reuse && (parent == null || parent.GetGlobalNPC<NpcEncounterIdentity>().GetIdentity(parent) <= 0)) return;
                if (slamWarningFrames < 10 || wave.width != FurnaceSlamWaveProjectile.AnchorSize)
                {
                    FailWipe("furnace slam wave arrived without its warning or with the wrong anchor");
                    return;
                }
                slamWaveIdentity = wave.identity;
                slamObservedDamage = wave.damage;
                if (reuse)
                {
                    slamSourceSlot = parent.whoAmI;
                    slamSourceEncounter = parent.GetGlobalNPC<NpcEncounterIdentity>().GetIdentity(parent);
                    if (server)
                    {
                        int shardType = ModContent.NPCType<global::XianXia.Content.NPCs.Enemies.IronShardSpirit>();
                        foreach (NPC shard in Main.ActiveNPCs)
                        {
                            if (shard.type != shardType || shard.ai[0] != slamSourceSlot) continue;
                            shard.active = false;
                            NetMessage.SendData(MessageID.SyncNPC, number: shard.whoAmI);
                        }
                    }
                }
            }
            else if (wave.identity != slamWaveIdentity)
                FailWipe("more than one furnace slam wave spawned");
            if (cancel)
            {
                if (server && parent != null && !slamSourceRemoved && wave.timeLeft <= 18)
                {
                    parent.active = false;
                    if (reuse)
                    {
                        int slot = NPC.NewNPC(Main.player[0].GetSource_Misc("LoopbackFurnaceReplacement"),
                            (int)anchor.X, (int)anchor.Y - 480, ModContent.NPCType<BlackFurnaceIronGolem>(),
                            Start: slamSourceSlot, Target: 0);
                        if (slot != slamSourceSlot) { FailWipe("furnace replacement did not reuse the original slot"); return; }
                        NPC replacement = Main.npc[slot];
                        replacement.GetGlobalNPC<NpcEncounterIdentity>().GetIdentity(replacement);
                        NetMessage.SendData(MessageID.SyncNPC, number: slot);
                    }
                    else NetMessage.SendData(MessageID.SyncNPC, number: parent.whoAmI);
                    slamSourceRemoved = true;
                    Report($"Loopback furnace slam source removed server id={wave.identity}");
                }
                long replacementEncounter = reuse && parent?.whoAmI == slamSourceSlot
                    ? parent.GetGlobalNPC<NpcEncounterIdentity>().GetIdentity(parent) : 0;
                bool sourceRetired = reuse ? replacementEncounter > slamSourceEncounter : parent == null;
                if (!slamCancellationObserved && sourceRetired && wave.ModProjectile.CanDamage() == false
                    && wave.timeLeft <= global::XianXia.Common.Projectiles.HostileJudgmentBeamProjectile.CancellationFade)
                {
                    slamCancellationObserved = true;
                    Report($"Loopback furnace slam harmless fade {role} id={wave.identity}");
                    if (reuse)
                        Report($"Loopback furnace slam same slot {role} slot={slamSourceSlot} from={slamSourceEncounter} to={replacementEncounter}");
                }
            }
            if (wall && role == "Reader1" && !slamWallVerified && wave.ModProjectile.CanDamage() == true)
            {
                Player player = Main.LocalPlayer;
                if (wave.ModProjectile.Colliding(wave.Hitbox, player.Hitbox) != true
                    || wave.ModProjectile.CanHitPlayer(player)
                    || Collision.CanHitLine(wave.Center, 1, 1, player.Center, 1, 1))
                {
                    FailWipe("furnace slam wall fixture did not block a player inside the wave");
                    return;
                }
                slamWallVerified = true;
                Report("Loopback furnace slam wall verified Reader1");
            }
            if (mine && !slamWallRemoved)
            {
                bool OpeningClear() => !Main.tile[x - 3, y - 1].HasTile
                    && !Main.tile[x - 3, y].HasTile && !Main.tile[x - 3, y + 1].HasTile;
                if (role == "Reader1" && slamWallVerified && wave.timeLeft <= 22 && !OpeningClear())
                {
                    const int slot = 8;
                    Player player = Main.LocalPlayer;
                    Item previous = player.inventory[slot];
                    try
                    {
                        player.inventory[slot] = new Item(ItemID.Picksaw);
                        for (int dy = -1; dy <= 1; dy++)
                            if (Main.tile[x - 3, y + dy].HasTile)
                                UseAuditItemOnTile(player, slot, x - 3, y + dy, player.Center);
                    }
                    finally { player.inventory[slot] = previous; }
                }
                if (OpeningClear())
                {
                    if (!Main.tile[x - 3, y - 2].HasTile || !Main.tile[x - 3, y + 2].HasTile)
                    {
                        FailWipe("furnace slam mining fixture removed stone beyond the opening");
                        return;
                    }
                    slamWallRemoved = true;
                    Report($"Loopback furnace slam pick opening {role} id={wave.identity}");
                }
            }
            return;
        }
        if (slamWaveIdentity < 0) return;
        int loss = server ? 0 : 400 - Main.LocalPlayer.statLife;
        if (mine && !slamWallRemoved)
        {
            FailWipe("furnace slam expired before the mined opening was synchronized");
            return;
        }
        if (wall && role == "Reader1" && !slamWallVerified)
        {
            FailWipe("furnace slam expired before wall protection was verified");
            return;
        }
        if (cancel && (!slamCancellationObserved || DownedBossSystem.DownedBosses.Contains("black_furnace_iron_golem")))
        {
            FailWipe("furnace slam cancellation did not fade or credited a kill");
            return;
        }
        bool expectHit = !cancel && (late ? role == "Reader1" : role == "Reader0" || FurnaceSlamBreach);
        if (!server && (expectHit ? loss <= 0 || loss != slamHitDamage : loss != 0 || slamHitDamage != 0))
        {
            FailWipe($"furnace slam invalid loss={loss} hit={slamHitDamage}");
            return;
        }
        Report($"Loopback furnace slam complete {role} id={slamWaveIdentity} damage={slamObservedDamage} loss={loss}");
        role = null;
    }

    internal void RecordFurnaceSlamHit(Player player, Projectile projectile, Player.HurtInfo hit)
    {
        bool breachGuest = role == "Reader1" && FurnaceSlamBreach;
        bool expectHit = FurnaceSlamLate ? role == "Reader1" : role == "Reader0" || breachGuest;
        if (!slamClientReady || !expectHit || player != Main.LocalPlayer
            || projectile.ModProjectile is not FurnaceSlamWaveProjectile) return;
        if (slamHitDamage > 0 || System.Math.Abs(player.Center.X - projectile.Center.X) <= FurnaceSlamWaveProjectile.AnchorSize)
        {
            FailWipe("furnace slam hit repeated or did not exercise the extended hitbox");
            return;
        }
        if (breachGuest && (!slamWallVerified || projectile.identity != slamWaveIdentity
            || !Collision.CanHitLine(projectile.Center, 1, 1, player.Center, 1, 1)))
        {
            FailWipe("furnace slam hit before wall removal was synchronized");
            return;
        }
        slamHitDamage = hit.Damage;
    }
}
