using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using XianXia.Common.Items;
using XianXia.Common.Players;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private CultivationWeaponItem[] castItems;
    private int castStep, castCost;
    private readonly int[] castIds = new int[2];
    private bool castPaid;

    private void CheckCasts(bool server)
    {
        if (Main.player.Take(2).Any(p => !p.active || p.dead ||
            server && !p.GetModPlayer<XianXiaPlayer>().NetworkInitialized)) return;
        if (!server)
        {
            var local = Main.LocalPlayer;
            local.Center = new Vector2((Main.spawnTileX + Main.myPlayer * 5) * 16, (Main.spawnTileY - 24) * 16);
            local.velocity = Vector2.Zero;
            local.fallStart = Main.spawnTileY - 24;
            if (wormTicks % 5 == 0)
                NetMessage.SendData(MessageID.PlayerControls, number: Main.myPlayer);
            Main.LocalPlayer.immune = true;
            Main.LocalPlayer.immuneTime = 2;
        }
        if (!File.Exists(Path.Combine(Main.SavePath, $"equip-{castStep}.enabled"))) return;
        var sample = castItems[castStep];
        if (++wormTicks == 1)
        {
            castIds[0] = castIds[1] = -1;
            castPaid = false;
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
                p.GetModPlayer<XianXiaPlayer>().ResourceRevision == castStep &&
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
        foreach (var shot in Main.ActiveProjectiles)
        {
            if (shot.owner is not (0 or 1) || shot.type != Main.player[shot.owner].HeldItem.shoot) continue;
            if (castIds[shot.owner] >= 0 && castIds[shot.owner] != shot.identity)
            {
                FailWipe($"duplicate cast {sample.Name}");
                return;
            }
            if (castIds[shot.owner] < 0)
                Report($"Loopback observed {role} {sample.Name} owner={shot.owner} pos={shot.Center}");
            castIds[shot.owner] = shot.identity;
        }
        if (!server)
        {
            var state = Main.LocalPlayer.GetModPlayer<XianXiaPlayer>();
            if (state.ResourceRevision == castStep + 1 && state.spiritualEnergy == 530 - castCost
                && (state.arrayDeploymentCooldown > 0) == sample.DeploysArray) castPaid = true;
        }
        bool done = castIds.All(id => id >= 0) && (server || castPaid)
            && Main.player.Take(2).All(p => p.GetModPlayer<XianXiaPlayer>().ResourceRevision == castStep + 1);
        if (done && stable >= 45)
        {
            Report($"Loopback cast {role} step={castStep} item={sample.Name} ids={castIds[0]},{castIds[1]} cost={castCost} array={sample.DeploysArray}");
            if (++castStep == castItems.Length) role = null;
            stable = wormTicks = 0;
            matched = false;
        }
        else if (stable > 180) FailWipe($"cast {sample.Name} ids={castIds[0]},{castIds[1]} cost={castCost} paid={castPaid} {CastStatus()}");
    }

    private static string CastStatus() => string.Join(" ", Main.player.Take(2).Select(p =>
        $"{p.HeldItem.ModItem?.Name}:{p.HeldItem.shoot}@{p.Center}/{p.GetModPlayer<XianXiaPlayer>().spiritualEnergy}/{p.GetModPlayer<XianXiaPlayer>().ResourceRevision}"));
}
