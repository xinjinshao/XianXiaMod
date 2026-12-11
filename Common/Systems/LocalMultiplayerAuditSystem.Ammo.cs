using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Common.Players;
using XianXia.Content.Items.Weapons;
using XianXia.Content.Projectiles;

namespace XianXia.Common.Systems;

public sealed class LoopbackAmmoInput : ModPlayer
{
    public override bool IsLoadingEnabled(Mod mod) =>
        System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-xianxia-loopback") >= 0
        && File.Exists(Path.Combine(Main.SavePath, "ammo.enabled"));

    public override bool PreItemCheck()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient && Player.whoAmI == Main.myPlayer)
            ModContent.GetInstance<LocalMultiplayerAuditSystem>().ApplyAmmoInput(Player);
        return true;
    }
}

public sealed partial class LocalMultiplayerAuditSystem
{
    private int ammoStep;
    private bool ammoInput;
    private readonly int[] arrowIds = new int[2];

    internal void ApplyAmmoInput(Player actor)
    {
        if (role == null || phase != Phase.Ammo || Main.worldName != "SummonProbe" || actor.name != role) return;
        actor.controlUseTile = false;
        actor.controlUseItem = ammoInput;
        if (!ammoInput) return;
        ammoInput = false;
        actor.releaseUseItem = true;
        Main.mouseX = (int)(actor.Center.X - Main.screenPosition.X);
        Main.mouseY = (int)(actor.Center.Y - Main.screenPosition.Y) + 200;
        Report($"Loopback input {role} step={ammoStep} available={actor.HasAmmo(actor.HeldItem)}");
    }

    private void CheckAmmo(bool server)
    {
        if (!server)
        {
            var actor = Main.LocalPlayer;
            actor.Center = new Vector2((Main.spawnTileX + 5 * Main.myPlayer) * 16, (Main.spawnTileY - 24) * 16);
            actor.velocity = Vector2.Zero;
            actor.fallStart = Main.spawnTileY - 24;
            actor.immune = true;
            actor.immuneTime = 2;
        }
        if (Main.player.Take(2).Any(p => !p.active || p.dead || server && !p.GetModPlayer<XianXiaPlayer>().NetworkInitialized)) return;
        int bow = ModContent.ItemType<TalismanCrossbow>(), arrow = ModContent.ItemType<CinnabarTalismanArrow>();
        int special = ModContent.ProjectileType<CinnabarArrowProjectile>();
        if (++wormTicks == 1 && !server)
        {
            var actor = Main.LocalPlayer;
            var file = Main.ActivePlayerFileData;
            if (file.IsCloudSave || file.Player != actor || Path.GetFullPath(file.Path) !=
                Path.GetFullPath(Path.Combine(Main.SavePath, "Players", role + ".plr")))
            { FailWipe("unexpected ammo character"); return; }
            actor.selectedItem = 0;
            for (int i = 0; i < 58; ++i)
            {
                int type = i switch { 0 => bow, 1 => ItemID.WoodenArrow, 54 => arrow, _ => 0 };
                if (type == 0 && actor.inventory[i].ammo != AmmoID.Arrow) continue;
                actor.inventory[i] = type == 0 ? new Item() : new Item(type);
                NetMessage.SendData(MessageID.SyncEquipment, -1, -1, null, actor.whoAmI, i);
            }
            NetMessage.SendData(MessageID.PlayerControls, number: actor.whoAmI);
        }
        bool Inventory(Player p, int step) => p.HeldItem.type == bow &&
            RewardCount(p.whoAmI, arrow) == (step == 0 ? 1 : 0) &&
            RewardCount(p.whoAmI, ItemID.WoodenArrow) == (step < 2 ? 1 : 0) &&
            p.GetModPlayer<XianXiaPlayer>().ResourceRevision == 0;
        if (!matched)
        {
            if (wormTicks < 180 || !Main.player.Take(2).All(p => Inventory(p, ammoStep))) return;
            arrowIds[0] = arrowIds[1] = -1;
            matched = true;
            Report($"Loopback ammo ready {role} step={ammoStep} ok");
        }
        if (!File.Exists(Path.Combine(Main.SavePath, $"arrow-{ammoStep}.enabled"))) return;
        if (++stable == 1 && !server) ammoInput = true;
        bool active = false;
        foreach (var shot in Main.ActiveProjectiles)
        {
            if (shot.owner is not (0 or 1) || shot.type != special && shot.type != ProjectileID.WoodenArrowFriendly) continue;
            if (ammoStep == 2 || shot.type != (ammoStep == 0 ? special : ProjectileID.WoodenArrowFriendly) ||
                arrowIds[shot.owner] >= 0 && arrowIds[shot.owner] != shot.identity)
            { FailWipe($"unexpected arrow step={ammoStep} type={shot.type} owner={shot.owner}"); return; }
            arrowIds[shot.owner] = shot.identity;
            active = true;
        }
        if (stable > 360)
        {
            string counts = string.Join("/", Main.player.Take(2).Select(p => $"{RewardCount(p.whoAmI, arrow)},{RewardCount(p.whoAmI, ItemID.WoodenArrow)}"));
            FailWipe($"ammo timeout step={ammoStep} ids={arrowIds[0]},{arrowIds[1]} counts={counts}");
            return;
        }
        if (stable < 90 || active || ammoInput || ammoStep < 2 && arrowIds.Any(i => i < 0) ||
            !Main.player.Take(2).All(p => Inventory(p, ammoStep + 1))) return;
        Report($"Loopback ammo result {role} step={ammoStep} ids={arrowIds[0]},{arrowIds[1]} wood={RewardCount(0, ItemID.WoodenArrow)},{RewardCount(1, ItemID.WoodenArrow)}");
        matched = false;
        stable = 0;
        if (++ammoStep == 3) role = null;
    }
}
