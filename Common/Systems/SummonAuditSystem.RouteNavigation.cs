using System;
using System.Reflection;
using Terraria;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using XianXia.Common.UI;
using XianXia.Content.Items.HandGenerated;
namespace XianXia.Common.Systems;
public partial class SummonAuditSystem
{
    private static void AuditRouteNavigation(Action<bool,string> check)
    {
        Player previous = Main.player[0]; int local = Main.myPlayer;
        bool menu = Main.gameMenu, blocked = Main.blockInput, chat = Main.drawingPlayerChat, inventory = Main.playerInventory; Item mouse = Main.mouseItem;
        var world = ModContent.GetInstance<DownedBossSystem>(); var saved = new TagCompound(); world.SaveWorldData(saved);
        try {
            Main.myPlayer = 0; Main.gameMenu = Main.blockInput = Main.drawingPlayerChat = false; Main.playerInventory = true; Main.mouseItem = new Item();
            var actor = new Player { whoAmI = 0, active = true, selectedItem = 1 }; Main.player[0] = actor;
            actor.inventory[1].SetDefaults(ModContent.ItemType<RouteMaterial>()); actor.inventory[1].stack = 2; Item material = actor.inventory[1];
            var ui = new EndgameRouteUIState(); const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            void Set(string field,object value) => typeof(EndgameRouteUIState).GetField(field,flags).SetValue(ui,value);
            object Read(string field) => typeof(EndgameRouteUIState).GetField(field, flags).GetValue(ui);
            bool Valid() => (bool)typeof(EndgameRouteUIState).GetMethod("ValidSelection",flags).Invoke(ui,null);
            void Confirm() => typeof(EndgameRouteUIState).GetMethod("ConfirmSelection",flags).Invoke(ui,null);
            Set("slot",1); Set("selectedItem",material); Set("selected",DownedBossSystem.EndgameRoute.None);
            const string missingAltar = "Mods.XianXia.Routes.NeedAltar";
            ui.TrackRequirement(missingAltar);
            Set("confirmationFeedback", "Previous rejection");
            check(!ui.TrackRequirement(missingAltar) && (string)Read("confirmationFeedback") == "Previous rejection",
                "native repeated requirement check preserves relevant confirmation feedback");
            Set("confirmationWait", 60);
            Set("confirmationId", 6u);
            check(ui.TrackRequirement("") && Read("confirmationFeedback") == null
                && (int)Read("confirmationWait") == 60 && (uint)Read("confirmationId") == 6,
                "native requirement recovery clears obsolete text while preserving a pending request");
            Set("confirmationWait", 0);
            Set("confirmationId", 0u);
            check(Valid(),"native route navigation validates actual held material without constructing graphics");
            Confirm(); check(material.stack == 2,"native route confirmation with no preview consumes nothing");
            Set("selected",DownedBossSystem.EndgameRoute.SeverHeaven);
            for (int invalid = 0; invalid < 12; invalid++) {
                switch (invalid) {
                    case 0: Main.playerInventory = false; break;
                    case 1: Main.blockInput = true; break;
                    case 2: Main.drawingPlayerChat = true; break;
                    case 3: actor.dead = true; break;
                    case 4: actor.noItems = true; break;
                    case 5: actor.frozen = true; break;
                    case 6: actor.selectedItem = 2; break;
                    case 7: Main.mouseItem = material.Clone(); break;
                    case 8: actor.inventory[1] = material.Clone(); break;
                    case 9: material.stack = 0; break;
                    case 10: Set("slot",58); break;
                    case 11: Set("selectedItem",null); break;
                }
                check(!Valid(),"native route preview rejects input inventory lifecycle cursor replacement empty stack and slot failures");
                Confirm(); check(material.stack == (invalid == 9 ? 0 : 2),"native invalid route confirmation does not consume material");
                Main.playerInventory = true; Main.blockInput = Main.drawingPlayerChat = false; actor.dead = actor.noItems = actor.frozen = false; actor.selectedItem = 1;
                Main.mouseItem = new Item(); material.stack = 2; actor.inventory[1] = material; Set("slot",1); Set("selectedItem",material);
            }
            var locked = new TagCompound(); world.SaveWorldData(locked); locked["chosenRoute"] = 1; world.LoadWorldData(locked);
            Confirm();
            typeof(EndgameRouteUIState).GetMethod("SelectRoute",flags).Invoke(ui,new object[] { DownedBossSystem.EndgameRoute.AcceptStarAbyss });
            check(material.stack == 2 && DownedBossSystem.ChosenRoute == DownedBossSystem.EndgameRoute.RebuildHeaven
                && (DownedBossSystem.EndgameRoute)typeof(EndgameRouteUIState).GetField("selected",flags).GetValue(ui) == DownedBossSystem.EndgameRoute.SeverHeaven,
                "native locked world cannot change route preview or submit old confirmation");
            Set("confirmationWait", 120);
            Set("confirmationId", 7u);
            Set("confirmationFeedback", "Previous rejection");
            Set("revealRequirement", true);
            check(ui.ApplyWorldRouteLock(DownedBossSystem.ChosenRoute)
                && (int)Read("confirmationWait") == 0 && (uint)Read("confirmationId") == 7
                && Read("confirmationFeedback") == null && !(bool)Read("revealRequirement")
                && (DownedBossSystem.EndgameRoute)Read("selected") == DownedBossSystem.EndgameRoute.None
                && !ui.ReceiveRejection(8u, "Unrelated rejection")
                && ui.ReceiveRejection(7u, "Late rejection")
                && (uint)Read("confirmationId") == 0 && Read("confirmationFeedback") == null,
                "native route lock consumes the late matching rejection without replacing the locked summary");
            check(!ui.ApplyWorldRouteLock(DownedBossSystem.ChosenRoute),
                "native repeated route lock does not reset the panel again");
            var routeContent = new Terraria.UI.UIElement();
            var choice = new Terraria.UI.UIElement();
            var close = new Terraria.UI.UIElement();
            routeContent.Append(choice);
            routeContent.Append(close);
            EndgameRouteUIState.SetChoiceVisible(routeContent, choice, false);
            EndgameRouteUIState.SetChoiceVisible(routeContent, choice, false);
            check(choice.Parent == null && close.Parent == routeContent,
                "native locked route controls leave the layout and keep the close control");
            EndgameRouteUIState.SetChoiceVisible(routeContent, choice, true);
            EndgameRouteUIState.SetChoiceVisible(routeContent, choice, true);
            check(choice.Parent == routeContent && close.Parent == routeContent,
                "native reopening an unlocked route panel restores the choice control");
            locked["chosenRoute"] = 3;
            world.LoadWorldData(locked);
            check(ui.ApplyWorldRouteLock(DownedBossSystem.ChosenRoute),
                "native route panel refreshes for a different committed world route");
            DownedBossSystem.DownedBosses.Remove("old_heaven_dao_core");
            ui.ApplyWorldRouteLock(DownedBossSystem.ChosenRoute);
            string coreHint = Terraria.Localization.Language.GetTextValue("Mods.XianXia.Routes.LockedRewardNeedsCore");
            string lockedSummary = EndgameRouteUIState.LockedRouteSummary(DownedBossSystem.ChosenRoute);
            check(lockedSummary.Contains(HeavenDaoRouteHint.DescribeRoute(DownedBossSystem.ChosenRoute))
                && lockedSummary.Contains(Terraria.Localization.Language.GetTextValue(EndgameRouteTransactions.WorldRouteLocked))
                && !lockedSummary.Contains(Terraria.Localization.Language.GetTextValue("Mods.XianXia.Routes.AlreadyChosen"))
                && EndgameRouteTransactions.PreviewRequirementFailure(actor) == EndgameRouteTransactions.WorldRouteLocked,
                "native locked route summary and held-item preview use neutral world status after confirmation");
            check(lockedSummary.Contains(coreHint) && !coreHint.StartsWith("Mods.XianXia.", StringComparison.Ordinal),
                "native locked route summary explains the missing Core record without offering to reselect");
            DownedBossSystem.DownedBosses.Add("old_heaven_dao_core");
            check(ui.ApplyWorldRouteLock(DownedBossSystem.ChosenRoute)
                && !EndgameRouteUIState.LockedRouteSummary(DownedBossSystem.ChosenRoute).Contains(coreHint)
                && !ui.ApplyWorldRouteLock(DownedBossSystem.ChosenRoute) && material.stack == 2,
                "native locked panel refreshes once for Core progress on the same route and preserves the material");
            check(EndgameRouteUIState.ScrollPosition(20, CultivationPanelFocus.NavigationAction.ScrollUp) == 0
                && EndgameRouteUIState.ScrollPosition(20, CultivationPanelFocus.NavigationAction.ScrollDown) == 80
                && EndgameRouteUIState.ScrollPosition(20, CultivationPanelFocus.NavigationAction.Ignore) == 20,
                "native route scroll steps clamp at the top and ignore conflicting input");
        } finally { world.LoadWorldData(saved); Main.player[0] = previous; Main.myPlayer = local; Main.gameMenu = menu; Main.blockInput = blocked; Main.drawingPlayerChat = chat; Main.playerInventory = inventory; Main.mouseItem = mouse; }
        check(ReferenceEquals(Main.player[0],previous) && ReferenceEquals(Main.mouseItem,mouse),"native route navigation fixture restores player and cursor context");
    }
}
