using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Content.NPCs.Enemies;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private const int ShallowContactLife = 100;
    private int shallowContactSlot = -1, shallowContactDamage, shallowContactFrames, shallowContactLoss;
    private int shallowContactType;
    private int? shallowPreviousLife;
    private bool shallowContactReady, shallowContactArmed, shallowContactDone;
    private bool shallowBatShot;
    private bool shallowWormDash;

    private void CheckShallowContact(bool server, Player owner, Player peer, Player local, string shared, Point floor)
    {
        string targetFile = Path.Combine(shared, "shallow-contact-target.txt");
        if (shallowContactType == 0)
        {
            string target = File.ReadAllText(Path.Combine(Main.SavePath, "shallow-contact.enabled")).Trim();
            shallowBatShot = target is "bat-shot" or "bat-wall" or "bat-impact" or "bat-dodge";
            shallowBatWall = target == "bat-wall";
            shallowBatImpact = target == "bat-impact";
            shallowBatDodge = target == "bat-dodge";
            shallowWormDash = target is "worm-dash" or "worm-wall" or "worm-retarget";
            shallowWormWall = target == "worm-wall";
            shallowWormRetarget = target == "worm-retarget";
            shallowContactType = target switch
            {
                "" or "slime" => ModContent.NPCType<WanderingSpiritSlime>(),
                "worm" or "worm-dash" or "worm-wall" or "worm-retarget" => ModContent.NPCType<ShatteredJadeWorm>(),
                "bat" or "bat-shot" or "bat-wall" or "bat-impact" or "bat-dodge" => ModContent.NPCType<TalismanBat>(),
                _ => 0,
            };
            if (shallowContactType == 0)
            {
                FailWipe($"Unknown shallow contact target: {target}");
                return;
            }
        }
        if (local != null && shallowPreviousLife == null)
        {
            shallowPreviousLife = local.statLife;
            local.statLife = ShallowContactLife;
            NetMessage.SendData(MessageID.PlayerLifeMana, number: local.whoAmI);
        }
        if (server && shallowContactSlot < 0 && InPopulationBiome(owner) && InPopulationBiome(peer)
            && owner.statLife == ShallowContactLife && peer.statLife == ShallowContactLife)
        {
            foreach (NPC npc in Main.ActiveNPCs)
            {
                if (npc.type != shallowContactType || Math.Abs(npc.Center.X - floor.X * 16) > 100 * 16
                    || Math.Abs(npc.Center.Y - floor.Y * 16) > 60 * 16) continue;
                shallowContactSlot = npc.whoAmI;
                // Move the naturally spawned enemy into the loaded chamber with its original stats and AI.
                npc.Bottom = shallowWormDash ? new Vector2((floor.X + 10) * 16 + 8, floor.Y * 16 - 1)
                    : shallowBatShot
                    ? new Vector2((floor.X + 4) * 16 + 8, floor.Y * 16 - 50)
                    : new Vector2(floor.X * 16 + 8, floor.Y * 16 - 1);
                npc.velocity = Vector2.Zero;
                npc.netUpdate = true;
                NetMessage.SendData(MessageID.SyncNPC, number: npc.whoAmI);
                File.WriteAllText(targetFile + ".tmp", $"{shallowContactSlot}");
                File.Move(targetFile + ".tmp", targetFile, true);
                Report($"Loopback shallow contact natural slot={shallowContactSlot} type={npc.ModNPC.Name}");
                break;
            }
        }
        else if (!server && shallowContactSlot < 0 && File.Exists(targetFile)
            && int.TryParse(File.ReadAllText(targetFile), out int slot))
            shallowContactSlot = slot;

        if (shallowContactSlot < 0 || shallowContactSlot >= Main.maxNPCs) return;
        NPC enemy = Main.npc[shallowContactSlot];
        if (!enemy.active || enemy.type != shallowContactType) return;
        bool exposed = File.Exists(Path.Combine(shared, "shallow-contact-expose.enabled"));
        if (shallowWormDash)
            PositionShallowWorm((ShatteredJadeWorm)enemy.ModNPC, owner, peer, local, floor, exposed);
        if (shallowBatShot)
        {
            enemy.Center = new Vector2((floor.X + (shallowBatDodge ? 1 : 4)) * 16 + 8,
                floor.Y * 16 - (shallowBatDodge ? owner.height / 2f : 63));
            enemy.velocity = Vector2.Zero;
            enemy.aiStyle = -1;
            enemy.target = owner.whoAmI;
        }
        if (!shallowContactReady)
        {
            if (owner.statLife != ShallowContactLife || peer.statLife != ShallowContactLife) return;
            shallowContactReady = true;
            Report($"Loopback shallow contact ready {role} slot={shallowContactSlot}");
        }
        if (shallowContactDone || !exposed) return;

        if (local != null)
        {
            Vector2 position = shallowBatShot
                ? new Vector2((floor.X + (local == owner ? -3 : -10)) * 16 + 8, enemy.Center.Y)
                : local == owner ? enemy.Center : new Vector2((floor.X + 9) * 16 + 8, floor.Y * 16 - local.height / 2f);
            if (shallowBatDodge)
                position = new Vector2((floor.X + (local == owner ? -3 : 10)) * 16 + 8, floor.Y * 16 - local.height / 2f);
            if (!shallowWormDash && (!shallowBatDodgeStarted || local != owner))
                PinCompanionPlayer(local, position);
            else if (shallowBatDodgeMoveTicks++ < 26)
                local.velocity.Y = -4f;
            if (!shallowContactArmed)
            {
                local.immune = false;
                local.immuneTime = 0;
                Array.Clear(local.hurtCooldowns);
                shallowContactArmed = true;
            }
        }
        Player receiver = shallowWormRetarget ? peer : owner;
        Player observer = shallowWormRetarget ? owner : peer;
        if (shallowWormDash)
        {
            var worm = (ShatteredJadeWorm)enemy.ModNPC;
            if ((!shallowWormWall || CheckShallowWormWall(worm, owner, server, floor))
                && (!shallowWormRetarget || CheckShallowWormRetarget(worm, owner, peer, server, floor, shared)))
                ObserveShallowWormDash(worm, receiver, server);
        }
        if (shallowBatShot && (!shallowBatWall || CheckShallowBatWall((TalismanBat)enemy.ModNPC, owner, server, floor)))
            CheckShallowBatShot((TalismanBat)enemy.ModNPC, owner, server, shared);
        if (shallowBatDodge)
        {
            CheckShallowBatDodge(owner, peer);
            return;
        }
        if (shallowBatImpact)
        {
            CheckShallowBatImpact(owner, peer, server, floor);
            return;
        }
        if (observer.statLife != ShallowContactLife)
        {
            FailWipe("Unexpected damage to the shallow contact observer");
            return;
        }
        int loss = ShallowContactLife - receiver.statLife;
        if (loss <= 0) return;
        if ((local == receiver && loss != shallowContactDamage) || (shallowContactLoss != 0 && loss != shallowContactLoss))
        {
            FailWipe($"Shallow contact lost unexpected life: observed={loss} nativeHit={shallowContactDamage}");
            return;
        }
        shallowContactLoss = loss;
        if (++shallowContactFrames < 15) return;
        shallowContactDone = true;
        Report($"Loopback shallow contact settled {role} loss={loss} life={receiver.statLife} observer={observer.statLife}");
    }

    internal void RecordShallowContact(Player player, NPC npc, Player.HurtInfo hit)
    {
        if (role != (shallowWormRetarget ? "Reader1" : "Reader0") || !shallowContactArmed || player != Main.LocalPlayer
            || npc.whoAmI != shallowContactSlot || npc.type != shallowContactType) return;
        if (shallowWormDash && !shallowWormDashSeen && npc.ModNPC is ShatteredJadeWorm worm)
            ObserveShallowWormDash(worm, player, false);
        if (shallowBatShot || shallowWormDash && !shallowWormDashSeen || shallowContactDamage != 0 || hit.Damage <= 0)
        {
            FailWipe("Shallow contact received an invalid or repeated enemy hit");
            return;
        }
        shallowContactDamage = hit.Damage;
        Report($"Loopback shallow contact native hit {role} damage={hit.Damage} defense={(int)player.statDefense} type={npc.ModNPC.Name}");
    }
}
