using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.GameContent.UI.Elements;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;
using XianXia.Common.Systems;
using XianXia.Content.Items.HandGenerated;

namespace XianXia.Common.UI;

public class EndgameRouteUIState : UIState
{
    private const int ConfirmationWaitFrames = 120;
    private UIPanel panel;
    private UIText summary, title;
    private UIElement content;
    private ResponsiveTextButton cancel;
    private float lastLayoutWidth = -1;
    private DownedBossSystem.EndgameRoute displayedWorldRoute;
    private bool displayedCoreDefeat;
    private string lastRequirement;
    private int requirementRefreshTimer;
    private bool revealRequirement;
    private int confirmationWait;
    private static uint nextConfirmationId;
    private uint confirmationId;
    private string confirmationFeedback;
    private bool serverRouteLocked;
    private UIList description;
    private UIScrollbar scrollbar;
    private readonly System.Collections.Generic.Dictionary<DownedBossSystem.EndgameRoute,ResponsiveTextButton> routeButtons = new();
    private ResponsiveTextButton confirm;
    private int slot;
    private Item selectedItem;
    private DownedBossSystem.EndgameRoute selected;
    private static string Text(string key, params object[] args) => Language.GetTextValue("Mods.XianXia.Routes." + key, args);
    internal static bool HasSelectedMaterial(Player player, int inventorySlot)
    {
        if (inventorySlot < 0 || inventorySlot >= Math.Min(58,player.inventory.Length) || inventorySlot != player.selectedItem)
            return false;
        Item item = player.inventory[inventorySlot];
        return item != null && item.type == ModContent.ItemType<RouteMaterial>() && item.stack > 0;
    }

    public bool SelectMaterial(int inventorySlot, bool panelAlreadyOpen = false)
    {
        if (!HasSelectedMaterial(Main.LocalPlayer,inventorySlot)) return false;
        if (panelAlreadyOpen && slot == inventorySlot && ReferenceEquals(Main.LocalPlayer.inventory[inventorySlot], selectedItem))
            return false;
        slot = inventorySlot; selectedItem = Main.LocalPlayer.inventory[slot]; selected = DownedBossSystem.EndgameRoute.None;
        displayedWorldRoute = DownedBossSystem.EndgameRoute.None;
        requirementRefreshTimer = 0;
        revealRequirement = false;
        confirmationWait = 0;
        confirmationId = 0;
        confirmationFeedback = null;
        serverRouteLocked = false;
        title.SetText(Text("Title"));
        cancel.SetFullText(Text("Cancel"));
        foreach (var (route, button) in routeButtons)
        {
            button.SetFullText(Text(route.ToString()));
            button.BorderColor = Color.Black;
        }
        RefreshSummary(true); scrollbar.ViewPosition = 0;
        return true;
    }
    public override void OnInitialize()
    {
        panel = new UIPanel(); panel.HAlign = panel.VAlign = 0.5f;
        panel.Width.Set(680,0); panel.Height.Set(410,0); Append(panel);
        panel.SetPadding(12);
        description = new UIList(); description.Width.Set(-24,1); description.Height.Set(0,1); panel.Append(description);
        scrollbar = new UIScrollbar(); scrollbar.Left.Set(-20,1); scrollbar.Width.Set(20,0); scrollbar.Height.Set(0,1); panel.Append(scrollbar); description.SetScrollbar(scrollbar);
        content = new UIElement(); content.Width.Set(0,1); content.Height.Set(386,0); description.Add(content);
        title = new UIText("") { IsWrapped = true }; title.Width.Set(0,1); content.Append(title);
        summary = new UIText("",.85f) { IsWrapped = true }; summary.Top.Set(36,0); summary.Width.Set(0,1); content.Append(summary);
        for (int i = 1; i <= 3; i++) {
            var route = (DownedBossSystem.EndgameRoute)i;
            var button = new ResponsiveTextButton("",.85f);
            button.Width.Set(0,1); button.Height.Set(38,0);
            button.OnLeftClick += (_,_) => SelectRoute(route);
            routeButtons[route] = button;
            content.Append(button);
        }
        confirm = new ResponsiveTextButton("",.8f); confirm.Width.Set(0,1); confirm.Height.Set(40,0);
        confirm.OnLeftClick += (_,_) => ConfirmSelection(); content.Append(confirm);
        cancel = new ResponsiveTextButton("",.85f); cancel.Width.Set(0,1); cancel.Height.Set(40,0);
        cancel.OnLeftClick += (_,_) => ModContent.GetInstance<EndgameRouteUISystem>().Close(); content.Append(cancel);
    }
    private void SelectRoute(DownedBossSystem.EndgameRoute route)
    {
        if (serverRouteLocked || confirmationWait > 0 || !ValidSelection() || DownedBossSystem.ChosenRoute != DownedBossSystem.EndgameRoute.None || DaoArtifactRules.Normalize((int)route) == DownedBossSystem.EndgameRoute.None) return;
        selected = route;
        confirmationId = 0;
        confirmationFeedback = null;
        foreach (var entry in routeButtons) entry.Value.BorderColor = entry.Key == route ? Color.Gold : Color.Black;
        RefreshSummary(true); scrollbar.ViewPosition = 0;
    }
    internal bool TrackRequirement(string failure)
    {
        if (failure == lastRequirement) return false;
        lastRequirement = failure;
        if (!serverRouteLocked) confirmationFeedback = null;
        return true;
    }

    private void RefreshSummary(bool force = false)
    {
        string failure = EndgameRouteTransactions.PreviewRequirementFailure(Main.LocalPlayer);
        if (!TrackRequirement(failure) && !force) return;
        bool waiting = confirmationWait > 0;
        bool canConfirm = !serverRouteLocked && !waiting && EndgameRouteTransactions.CanConfirmPreview(selected, failure);
        string label = serverRouteLocked ? Text("AlreadyChosen") : waiting ? Text("ConfirmPending") : selected == DownedBossSystem.EndgameRoute.None ? Text("ChooseFirst")
            : canConfirm ? Text("Confirm", Text(selected.ToString())) : Text("ConfirmUnavailable");
        confirm.SetFullText(label);
        confirm.BackgroundColor = canConfirm ? new Color(45, 75, 105) : new Color(45, 45, 50);
        string detail = serverRouteLocked || selected == DownedBossSystem.EndgameRoute.None ? "" : "\n\n" + Text(selected + "Description");
        string status = waiting ? Text("ConfirmPending") : confirmationFeedback
            ?? Language.GetTextValue(EndgameRouteTransactions.PreviewStatusKey(selected,failure));
        summary.SetText(Text("Warning") + detail + "\n\n" + status
            + "\n\n" + Text("NavigationHint")
            + "\n" + NavigationBindings(InputMode.Keyboard, "Keyboard")
            + "\n" + NavigationBindings(InputMode.XBoxGamepad, "Gamepad"));
        LayoutContent();
    }
    private static string NavigationBindings(InputMode mode, string device)
    {
        System.Collections.Generic.IReadOnlyList<string> Key(ModKeybind binding) => binding?.GetAssignedKeys(mode);
        return Text("NavigationBindings", CultivationPanelFocus.BindingArguments(Text(device), Text("Unbound"),
            Key(ArtifactKeybindSystem.RoutePreviousKey), Key(ArtifactKeybindSystem.RouteNextKey),
            Key(ArtifactKeybindSystem.RouteScrollUpKey), Key(ArtifactKeybindSystem.RouteScrollDownKey),
            Key(ArtifactKeybindSystem.RouteConfirmKey), Key(ArtifactKeybindSystem.RouteCancelKey)));
    }

    private void LayoutContent()
    {
        title.Recalculate(); summary.Top.Set(Math.Max(36,title.GetOuterDimensions().Height + 8),0); summary.Recalculate();
        float top = summary.Top.Pixels + summary.GetOuterDimensions().Height + 12;
        bool showChoices = displayedWorldRoute == DownedBossSystem.EndgameRoute.None;
        foreach (var button in routeButtons.Values)
        {
            SetChoiceVisible(content, button, showChoices);
            if (!showChoices) continue;
            button.Top.Set(top,0);
            top += 44;
        }
        SetChoiceVisible(content, confirm, showChoices);
        if (showChoices)
        {
            confirm.Top.Set(top + 8,0);
            top += 54;
        }
        cancel.Top.Set(top,0);
        content.Height.Set(top + 44,0);
        description.Recalculate(); lastLayoutWidth = content.GetInnerDimensions().Width;
    }

    internal static void SetChoiceVisible(UIElement container, UIElement choice, bool visible)
    {
        if (visible && choice.Parent != container)
            container.Append(choice);
        else if (!visible && choice.Parent == container)
            choice.Remove();
    }
    private void ConfirmSelection()
    {
        if (serverRouteLocked || confirmationWait > 0 || DaoArtifactRules.Normalize((int)selected) == DownedBossSystem.EndgameRoute.None || !ValidSelection() || DownedBossSystem.ChosenRoute != DownedBossSystem.EndgameRoute.None) return;
        confirmationFeedback = null;
        if (!EndgameRouteTransactions.CanConfirmPreview(selected, EndgameRouteTransactions.PreviewRequirementFailure(Main.LocalPlayer)))
        {
            revealRequirement = true;
            return;
        }
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            confirmationId = unchecked(++nextConfirmationId);
            if (confirmationId == 0) confirmationId = ++nextConfirmationId;
            confirmationWait = ConfirmationWaitFrames;
            revealRequirement = true;
            EndgameRouteTransactions.Request(Main.LocalPlayer, slot, selected, confirmationId);
        }
        else
        {
            EndgameRouteTransactions.Request(Main.LocalPlayer, slot, selected);
            ModContent.GetInstance<EndgameRouteUISystem>().Close();
        }
    }

    internal bool ReceiveRejection(uint requestId, string reason)
    {
        if (requestId == 0 || requestId != confirmationId) return false;
        confirmationId = 0;
        confirmationWait = 0;
        if (DownedBossSystem.ChosenRoute != DownedBossSystem.EndgameRoute.None) return true;
        serverRouteLocked = reason == Text("AlreadyChosen");
        confirmationFeedback = reason;
        revealRequirement = true;
        return true;
    }
    internal void AdvanceConfirmationWait()
    {
        if (confirmationWait <= 0 || --confirmationWait != 0) return;
        confirmationFeedback = Text("ConfirmTimedOut");
        revealRequirement = true;
    }
    internal bool ApplyWorldRouteLock(DownedBossSystem.EndgameRoute route)
    {
        if (route == DownedBossSystem.EndgameRoute.None) return false;
        bool coreDefeated = DownedBossSystem.OldHeavenDaoCoreDefeated;
        if (route == displayedWorldRoute && coreDefeated == displayedCoreDefeat) return false;
        displayedWorldRoute = route;
        displayedCoreDefeat = coreDefeated;
        confirmationWait = 0;
        confirmationFeedback = null;
        revealRequirement = false;
        selected = DownedBossSystem.EndgameRoute.None;
        return true;
    }
    internal static string LockedRouteSummary(DownedBossSystem.EndgameRoute route) =>
        Text("WorldRouteLocked") + "\n\n" + HeavenDaoRouteHint.DescribeRoute(route)
        + (DownedBossSystem.OldHeavenDaoCoreDefeated ? "" : "\n\n" + Language.GetTextValue(EndgameRouteTransactions.LockedRewardNeedsCore));

    internal static float ScrollPosition(float position, CultivationPanelFocus.NavigationAction action) => action switch
    {
        CultivationPanelFocus.NavigationAction.ScrollUp => Math.Max(0, position - 60),
        CultivationPanelFocus.NavigationAction.ScrollDown => position + 60,
        _ => position
    };
    private bool ValidSelection()
    {
        Player player = Main.LocalPlayer;
        return CultivationPanelFocus.CanInteractWithMaterialPanel(player) && Main.playerInventory
            && HasSelectedMaterial(player,slot) && ReferenceEquals(player.inventory[slot],selectedItem);
    }
    public override void Update(GameTime gameTime)
    {
        if (!ValidSelection() || Main.keyState.IsKeyDown(Keys.Escape) || ArtifactKeybindSystem.RouteCancelKey?.JustPressed == true) { ModContent.GetInstance<EndgameRouteUISystem>().Close(); return; }
        float scale = CultivationPanelLayoutRules.SafeScale(Main.UIScale);
        float width = CultivationPanelLayoutRules.FitExtent(Main.screenWidth,scale,680);
        float height = CultivationPanelLayoutRules.FitExtent(Main.screenHeight,scale,410);
        if (panel.Width.Pixels != width || panel.Height.Pixels != height)
        {
            panel.Width.Set(width,0); panel.Height.Set(height,0); panel.Recalculate();
        }
        if (Math.Abs(content.GetInnerDimensions().Width - lastLayoutWidth) > .01f) LayoutContent();
        if (panel.ContainsPoint(Main.MouseScreen / scale)) Main.LocalPlayer.mouseInterface = true;
        bool scrollUp = ArtifactKeybindSystem.RouteScrollUpKey?.JustPressed == true;
        bool scrollDown = ArtifactKeybindSystem.RouteScrollDownKey?.JustPressed == true;
        var worldRoute = DownedBossSystem.ChosenRoute;
        if (worldRoute != DownedBossSystem.EndgameRoute.None) {
            if (ApplyWorldRouteLock(worldRoute)) {
                summary.SetText(LockedRouteSummary(worldRoute));
                LayoutContent();
                scrollbar.ViewPosition = 0;
            }
            var scrollAction = CultivationPanelFocus.ResolveNavigation(false, false, scrollUp, scrollDown, false);
            scrollbar.ViewPosition = ScrollPosition(scrollbar.ViewPosition, scrollAction);
            base.Update(gameTime); return;
        }
        AdvanceConfirmationWait();
        if (revealRequirement)
        {
            revealRequirement = false;
            requirementRefreshTimer = 0;
            RefreshSummary(true);
            scrollbar.ViewPosition = 0;
        }
        else if (++requirementRefreshTimer >= 30) { requirementRefreshTimer = 0; RefreshSummary(); }
        var action = CultivationPanelFocus.ResolveNavigation(
            ArtifactKeybindSystem.RouteNextKey?.JustPressed == true,
            ArtifactKeybindSystem.RoutePreviousKey?.JustPressed == true,
            scrollUp,
            scrollDown,
            ArtifactKeybindSystem.RouteConfirmKey?.JustPressed == true);
        switch (action)
        {
            case CultivationPanelFocus.NavigationAction.Ignore:
                return;
            case CultivationPanelFocus.NavigationAction.Next:
            case CultivationPanelFocus.NavigationAction.Previous:
                SelectRoute(EndgameRouteTransactions.AdjacentPreview(selected, action == CultivationPanelFocus.NavigationAction.Previous));
                return;
            case CultivationPanelFocus.NavigationAction.ScrollUp:
            case CultivationPanelFocus.NavigationAction.ScrollDown:
                scrollbar.ViewPosition = ScrollPosition(scrollbar.ViewPosition, action);
                return;
            case CultivationPanelFocus.NavigationAction.Confirm:
                ConfirmSelection();
                return;
        }
        base.Update(gameTime);
    }
}
