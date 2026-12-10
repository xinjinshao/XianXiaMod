using System;
using System.Reflection;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using XianXia.Common.Items;
using XianXia.Common.Players;
using XianXia.Common.UI;
using XianXia.Content.Items.HandGenerated;
using XianXia.Content.Items.Materials;
using XianXia.Content.Items.Weapons;
using XianXia.Content.Tiles.Stations;
namespace XianXia.Common.Systems;
public partial class SummonAuditSystem
{
    private static void AuditRouteConfirm(Action<bool,string> check)
    {
        foreach (string label in new[] { "Title", "RebuildHeaven", "SeverHeaven", "AcceptStarAbyss", "Cancel" })
        {
            string key = "Mods.XianXia.Routes." + label;
            string value = Language.GetTextValue(key);
            check(!string.IsNullOrWhiteSpace(value) && value != key,
                $"native route panel opening label resolves in the active language: {label}");
        }
        foreach (int value in new[] { -1, 0, 1, 2, 3, 4 })
        {
            var route = (DownedBossSystem.EndgameRoute)value;
            string expected = value >= 1 && value <= 3 ? "ReadyToConfirm" : "ChooseFirst";
            check(EndgameRouteTransactions.PreviewStatusKey(route,"") == "Mods.XianXia.Routes." + expected,
                "native route preview requires a valid selection before reporting readiness");
            const string missingAltar = "Mods.XianXia.Routes.NeedAltar";
            check(EndgameRouteTransactions.PreviewStatusKey(route,missingAltar) == missingAltar,
                "native route preview prioritizes unmet requirements over selection status");
        }
        var previous = Main.player[0]; var connection = Netplay.Connection; int mode = Main.netMode,local = Main.myPlayer;
        bool menu = Main.gameMenu,blocked = Main.blockInput,chat = Main.drawingPlayerChat,inventory = Main.playerInventory; var mouse = Main.mouseItem;
        var world = ModContent.GetInstance<DownedBossSystem>(); var saved = new TagCompound(); world.SaveWorldData(saved);
        int x = Main.maxTilesX / 2,y = 12; Tile tile = Main.tile[x,y]; var original = AuditTileSnapshot.Capture(tile);
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        using var packetProbe = ModContent.GetInstance<global::XianXia.XianXia>().GetPacket();
        int payloadOffset = (int)packetProbe.BaseStream.Position;
        try {
            Main.gameMenu = Main.blockInput = Main.drawingPlayerChat = false; Main.playerInventory = true; Main.mouseItem = new Item(); Main.myPlayer = 0;
            foreach (int netMode in new[] { NetmodeID.SinglePlayer,NetmodeID.MultiplayerClient }) foreach (int route in new[] { 1,2,3 }) foreach (int failure in new[] { 0,1,2,3,4 }) {
                if (failure == 3 && netMode != NetmodeID.MultiplayerClient) continue;
                if (failure == 4 && netMode != NetmodeID.SinglePlayer) continue;
                Main.netMode = netMode; world.LoadWorldData(new TagCompound()); DownedBossSystem.DownedBosses.Add("old_heaven_dao_core");
                tile.HasTile = true; tile.TileType = (ushort)ModContent.TileType<DaoSeveringAltarTile>();
                var actor = new Player { active = true,whoAmI = 0,selectedItem = 0 }; Main.player[0] = actor; actor.Center = new Microsoft.Xna.Framework.Vector2(x * 16 + 8,y * 16 + 8);
                var state = actor.GetModPlayer<XianXiaPlayer>(); state.cultivationStage = CultivationStage.Tribulation;
                actor.inventory[0] = new Item(ModContent.ItemType<RouteMaterial>());
                var opening = new EndgameRouteUIState();
                check(!opening.SelectMaterial(-1) && !opening.SelectMaterial(58)
                    && !opening.SelectMaterial(actor.inventory.Length),
                    "native route preview refuses negative mouse and out-of-range inventory slots before reading them");
                actor.inventory[1] = actor.inventory[0].Clone();
                check(!opening.SelectMaterial(1) && EndgameRouteUIState.HasSelectedMaterial(actor,0),
                    "native route preview requires the currently selected material slot");
                actor.inventory[0].stack = 0;
                check(!opening.SelectMaterial(0), "native route preview refuses an exhausted material stack");
                actor.inventory[0].stack = 1;
                if (failure == 0) state.cultivationStage = CultivationStage.NascentSoul;
                if (failure == 1) DownedBossSystem.DownedBosses.Remove("old_heaven_dao_core");
                if (failure == 2) tile.HasTile = false;
                if (failure == 4)
                {
                    var transactions = actor.GetModPlayer<InscriptionPlayer>();
                    check(EndgameRouteTransactions.PreviewRequirementFailure(actor).Length == 0
                        && transactions.BeginTransaction()
                        && EndgameRouteTransactions.PreviewRequirementFailure(actor) == "Mods.XianXia.Routes.TransactionCoolingDown",
                        "native single-player route preview reports a shared transaction cooldown only while active");
                }
                var output = new AuditOutputSocket(true); Netplay.Connection = new RemoteServer { Socket = output };
                var ui = new EndgameRouteUIState();
                typeof(EndgameRouteUIState).GetField("slot",flags)!.SetValue(ui,0);
                typeof(EndgameRouteUIState).GetField("selectedItem",flags)!.SetValue(ui,actor.inventory[0]);
                typeof(EndgameRouteUIState).GetField("selected",flags)!.SetValue(ui,(DownedBossSystem.EndgameRoute)route);
                var resources = state.CaptureSnapshot(); var item = actor.inventory[0];
                actor.inventory[0] = item.Clone();
                check(!(bool)typeof(EndgameRouteUIState).GetMethod("ValidSelection",flags)!.Invoke(ui,null)!,
                    "native route preview invalidates when an identical material replaces the bound item");
                actor.inventory[0] = item;
                typeof(EndgameRouteUIState).GetMethod("ConfirmSelection",flags)!.Invoke(ui,null);
                if (failure == 3) {
                    byte[] payload = output.Sent.Count == 1 && output.Sent[0].Length >= payloadOffset
                        ? output.Sent[0][payloadOffset..] : Array.Empty<byte>();
                    check(payload.Length == 11 && payload[0] == 16 && payload[1] == 0
                        && BitConverter.ToInt32(payload,2) == item.type && payload[6] == route && BitConverter.ToUInt32(payload,7) != 0,
                        "native valid route preview submits exactly one request for the held material and selected route");
                    check(ReferenceEquals(item,actor.inventory[0]) && item.stack == 1 && state.CaptureSnapshot().Equals(resources)
                        && DownedBossSystem.ChosenRoute == DownedBossSystem.EndgameRoute.None,
                        "native client confirmation leaves consumption and route selection to the server");
                    var waiting = typeof(EndgameRouteUIState).GetField("confirmationWait",flags)!;
                    typeof(EndgameRouteUIState).GetMethod("ConfirmSelection",flags)!.Invoke(ui,null);
                    check((int)waiting.GetValue(ui)! > 0 && output.Sent.Count == 1,
                        "native client does not submit another route confirmation while waiting");
                    int remainingWait = (int)waiting.GetValue(ui)!;
                    check(!ui.SelectMaterial(0, panelAlreadyOpen: true) && (int)waiting.GetValue(ui)! == remainingWait
                        && (uint)typeof(EndgameRouteUIState).GetField("confirmationId", flags)!.GetValue(ui)! == BitConverter.ToUInt32(payload, 7)
                        && ReferenceEquals(actor.inventory[0], item) && output.Sent.Count == 1,
                        "native repeated use of the same held material leaves the open preview and pending request intact");
                    var feedback = typeof(EndgameRouteUIState).GetField("confirmationFeedback",flags)!;
                    var reveal = typeof(EndgameRouteUIState).GetField("revealRequirement",flags)!;
                    reveal.SetValue(ui,false);
                    waiting.SetValue(ui,2);
                    ui.AdvanceConfirmationWait();
                    check((int)waiting.GetValue(ui)! == 1 && feedback.GetValue(ui) == null && !(bool)reveal.GetValue(ui)!,
                        "native route confirmation keeps waiting through the penultimate frame");
                    ui.AdvanceConfirmationWait();
                    check((int)waiting.GetValue(ui)! == 0 && object.Equals(feedback.GetValue(ui),
                        Terraria.Localization.Language.GetTextValue("Mods.XianXia.Routes.ConfirmTimedOut"))
                        && (bool)reveal.GetValue(ui)!
                        && output.Sent.Count == 1 && item.stack == 1,
                        "native route timeout schedules feedback without resending or spending the material");
                    typeof(EndgameRouteUIState).GetMethod("ConfirmSelection",flags)!.Invoke(ui,null);
                    check(output.Sent.Count == 2 && item.stack == 1 && feedback.GetValue(ui) == null
                        && DownedBossSystem.ChosenRoute == DownedBossSystem.EndgameRoute.None,
                        "native client can retry after the wait ends without locally spending the route material");
                    if (output.Sent.Count == 2 && payload.Length == 11 && output.Sent[1].Length >= payloadOffset + 11)
                    {
                        uint originalId = BitConverter.ToUInt32(payload, 7);
                        uint retryId = BitConverter.ToUInt32(output.Sent[1], payloadOffset + 7);
                        check(retryId != originalId && !ui.ReceiveRejection(originalId, "stale")
                            && (int)waiting.GetValue(ui)! > 0, "native delayed route rejection cannot cancel a newer confirmation");
                        check(ui.ReceiveRejection(retryId, "current") && (int)waiting.GetValue(ui)! == 0
                            && (string)feedback.GetValue(ui)! == "current",
                            "native matching route rejection clears waiting and keeps the server reason");
                        typeof(EndgameRouteUIState).GetMethod("ConfirmSelection",flags)!.Invoke(ui,null);
                        uint lateId = (uint)typeof(EndgameRouteUIState).GetField("confirmationId",flags)!.GetValue(ui)!;
                        waiting.SetValue(ui,1);
                        ui.AdvanceConfirmationWait();
                        check(output.Sent.Count == 3 && lateId != retryId
                            && ui.ReceiveRejection(lateId, "late reason")
                            && !ui.ReceiveRejection(lateId, "duplicate")
                            && (string)feedback.GetValue(ui)! == "late reason"
                            && (int)waiting.GetValue(ui)! == 0 && item.stack == 1
                            && DownedBossSystem.ChosenRoute == DownedBossSystem.EndgameRoute.None,
                            "native matching rejection after timeout replaces the timeout once without changing inventory or world progress");
                        typeof(EndgameRouteUIState).GetMethod("ConfirmSelection",flags)!.Invoke(ui,null);
                        uint lockId = (uint)typeof(EndgameRouteUIState).GetField("confirmationId",flags)!.GetValue(ui)!;
                        string lockReason = Terraria.Localization.Language.GetTextValue("Mods.XianXia.Routes.AlreadyChosen");
                        check(lockId != 0 && ui.ReceiveRejection(lockId, lockReason)
                            && (int)waiting.GetValue(ui)! == 0 && DownedBossSystem.ChosenRoute == DownedBossSystem.EndgameRoute.None,
                            "native lock rejection arrives before the client world update");
                        ui.TrackRequirement("changed local requirement");
                        typeof(EndgameRouteUIState).GetMethod("ConfirmSelection",flags)!.Invoke(ui,null);
                        check(output.Sent.Count == 4 && item.stack == 1 && Equals(feedback.GetValue(ui), lockReason),
                            "native server lock feedback survives local refresh and blocks retry before world sync");
                    }
                    continue;
                }
                check(output.Sent.Count == 0 && ReferenceEquals(item,actor.inventory[0]) && item.stack == 1 && state.CaptureSnapshot().Equals(resources)
                    && DownedBossSystem.ChosenRoute == DownedBossSystem.EndgameRoute.None,"native route UI confirm rejects missing realm core or altar or shared cooldown without packet material or world changes");
                check((bool)typeof(EndgameRouteUIState).GetField("revealRequirement",flags)!.GetValue(ui)!
                    && (DownedBossSystem.EndgameRoute)typeof(EndgameRouteUIState).GetField("selected",flags)!.GetValue(ui)! == (DownedBossSystem.EndgameRoute)route,
                    "native blocked route UI confirm retains preview selection and schedules requirement feedback");
            }
            AuditEquipmentConfirmDuringCooldown(check, tile, x, y);
        } finally {
            original.Restore(tile); Main.player[0] = previous; Netplay.Connection = connection; Main.netMode = mode; Main.myPlayer = local;
            Main.gameMenu = menu; Main.blockInput = blocked; Main.drawingPlayerChat = chat; Main.playerInventory = inventory; Main.mouseItem = mouse; world.LoadWorldData(saved);
        }
    }

    private static void AuditEquipmentConfirmDuringCooldown(Action<bool,string> check, Tile tile, int x, int y)
    {
        Main.netMode = NetmodeID.SinglePlayer;
        tile.HasTile = true;
        tile.TileType = (ushort)ModContent.TileType<ArtifactForgeTile>();
        var actor = new Player { active = true, whoAmI = 0, selectedItem = 0 };
        Main.player[0] = actor;
        actor.Center = new Microsoft.Xna.Framework.Vector2(x * 16 + 8, y * 16 + 8);
        var needle = new Item(ModContent.ItemType<GreenwoodInscriptionNeedle>());
        var weapon = new Item(ModContent.ItemType<CloudpiercerFlyingSword>());
        var stones = new Item(ModContent.ItemType<LowGradeSpiritStone>()) { stack = InscriptionRules.SpiritStoneCost };
        actor.inventory[0] = needle;
        actor.inventory[1] = weapon;
        actor.inventory[2] = stones;
        var preview = new InscriptionUIState();
        const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
        var panelType = typeof(InscriptionUIState);
        panelType.GetField("toolType", fields)!.SetValue(preview, needle.type);
        panelType.GetField("selectedTool", fields)!.SetValue(preview, needle);
        var targetSlot = panelType.GetField("targetSlot", fields)!;
        targetSlot.SetValue(preview, 1);
        panelType.GetField("targetType", fields)!.SetValue(preview, weapon.type);
        panelType.GetField("selectedTarget", fields)!.SetValue(preview, weapon);
        panelType.GetField("previousWorldRoute", fields)!.SetValue(preview, (byte)DownedBossSystem.ChosenRoute);
        var tool = (InscriptionToolItem)needle.ModItem;
        var transactions = actor.GetModPlayer<InscriptionPlayer>();
        string beforeCooldown = InscriptionTransactions.PreviewRequirementFailure(actor, tool, weapon);
        bool started = transactions.BeginTransaction();
        check(beforeCooldown.Length == 0 && started
            && InscriptionTransactions.PreviewRequirementFailure(actor, tool, weapon) == "Mods.XianXia.Inscriptions.TransactionCoolingDown",
            "native registered equipment is ready before the shared cooldown and blocked during it");
        int cooldown = transactions.TransactionCooldown;
        var confirm = panelType.GetMethod("ConfirmSelection", fields)!;
        var reveal = panelType.GetField("revealConfirmationFailure", fields)!;
        confirm.Invoke(preview, null);
        check((int)targetSlot.GetValue(preview)! == 1 && (bool)reveal.GetValue(preview)!
            && transactions.TransactionCooldown == cooldown && needle.stack == 1 && stones.stack == InscriptionRules.SpiritStoneCost
            && ReferenceEquals(weapon, actor.inventory[1]) && InscribedEquipment.GetKind(weapon) == InscriptionKind.None,
            "native equipment confirmation retains the target and schedules feedback without spending while cooling down");
        reveal.SetValue(preview, false);
        weapon.prefix++;
        confirm.Invoke(preview, null);
        check((int)targetSlot.GetValue(preview)! == -1 && (bool)reveal.GetValue(preview)!
            && (bool)panelType.GetField("targetChanged", fields)!.GetValue(preview)!
            && needle.stack == 1 && stones.stack == InscriptionRules.SpiritStoneCost,
            "native confirmation of a changed target schedules the warning, clears the stale target and preserves the materials");
        reveal.SetValue(preview, false);
        panelType.GetField("targetChanged", fields)!.SetValue(preview, false);
        confirm.Invoke(preview, null);
        check((int)targetSlot.GetValue(preview)! == -1 && (bool)reveal.GetValue(preview)!
            && needle.stack == 1 && stones.stack == InscriptionRules.SpiritStoneCost,
            "native equipment confirmation without a selected target schedules guidance without spending materials");
    }
}
