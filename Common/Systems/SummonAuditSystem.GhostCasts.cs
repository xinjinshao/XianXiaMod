using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Common.Items;
using XianXia.Common.Players;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditGhostCasts(Action<bool, string> check)
    {
        var previous = Main.player[0];
        var connection = Netplay.Connection;
        int mode = Main.netMode, local = Main.myPlayer;
        var socket = new AuditOutputSocket(true);
        try
        {
            Main.myPlayer = 0;
            Netplay.Connection = new RemoteServer { Socket = socket };
            var actor = new Player { active = true, whoAmI = 0, selectedItem = 0 };
            Main.player[0] = actor;
            var state = actor.GetModPlayer<XianXiaPlayer>();
            check(state.TryInitializeNetwork(state.CaptureSnapshot()), "native ghost cast starts with a valid session");
            state.cultivationStage = CultivationStage.DaoSevering;
            state.spiritualEnergy = 100;
            actor.ghost = true;
            var prior = Main.projectile.Where(p => p.active).ToHashSet();
            var weapons = ModLoader.GetMod("XianXia").GetContent<ModItem>().OfType<CultivationWeaponItem>().ToArray();
            check(weapons.Length == 18 && weapons.Count(w => w.DeploysArray) == 3, "native ghost cast coverage");
            foreach (var sample in weapons)
            {
                Item item = actor.inventory[0] = new Item(sample.Type);
                var weapon = (CultivationWeaponItem)item.ModItem;
                var before = state.CaptureSnapshot();
                Main.netMode = NetmodeID.MultiplayerClient;
                socket.Sent.Clear();
                check(!weapon.Shoot(actor, null, actor.Center, Vector2.UnitX, item.shoot, item.damage, item.knockBack)
                    && socket.Sent.Count == 0, $"native ghost sends no cast request {sample.Name}");
                Main.netMode = NetmodeID.Server;
                WeaponShotTransactions.HandleRequest(actor, 0, item.type, actor.Center + Vector2.UnitX * 100);
                check(state.WeaponShotCooldown == 0 && state.CaptureSnapshot() == before,
                    $"native delayed ghost cast preserves cooldown and energy {sample.Name}");
                Main.netMode = NetmodeID.SinglePlayer;
                check(!WeaponShotTransactions.FirePrepared(actor, weapon, new Terraria.DataStructures.EntitySource_ItemUse_WithAmmo(actor, item, 0),
                    actor.Center, Vector2.UnitX, item.shoot, item.damage, item.knockBack, false)
                    && state.CaptureSnapshot() == before && !Main.projectile.Any(p => p.active && !prior.Contains(p)),
                    $"native ghost cannot commit prepared cast {sample.Name}");
            }
        }
        finally
        {
            Main.player[0] = previous;
            Main.netMode = mode;
            Main.myPlayer = local;
            Netplay.Connection = connection;
        }
    }
}
