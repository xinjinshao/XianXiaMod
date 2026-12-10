using System.Collections.Generic;
using Terraria;
using Terraria.ModLoader;
namespace XianXia.Common.Systems;

public static class CultivationPanelFocus
{
    internal enum HudDragTarget { None, SkillPanel, EnergyBar }
    private static HudDragTarget activeHudDrag;

    internal static bool HudDragActive => activeHudDrag != HudDragTarget.None;

    internal static bool TryBeginHudDrag(HudDragTarget target)
    {
        if (HudDragActive || target == HudDragTarget.None) return false;
        activeHudDrag = target;
        return true;
    }

    internal static void EndHudDrag(HudDragTarget target)
    {
        if (activeHudDrag == target) activeHudDrag = HudDragTarget.None;
    }

    internal static bool CanInteractWithMaterialPanel(Player player) =>
        !Main.gameMenu && !Main.blockInput && !Main.drawingPlayerChat && Main.mouseItem is { IsAir: true }
        && player is { active: true, dead: false, noItems: false, CCed: false };

    internal static bool CanInteractWithEnergyBar(Player player) =>
        !Main.dedServ && activeHudDrag != HudDragTarget.SkillPanel
        && CanInteractWithMaterialPanel(player) && !MaterialPanelOpen;

    internal static object[] BindingArguments(string device, string unbound, params IReadOnlyList<string>[] bindings)
    {
        var arguments = new object[bindings.Length + 1];
        arguments[0] = device;
        for (int i = 0; i < bindings.Length; i++)
        {
            var keys = bindings[i];
            arguments[i + 1] = keys == null || keys.Count == 0 ? unbound : string.Join(", ", keys);
        }
        return arguments;
    }

    internal enum NavigationAction { None, Ignore, Next, Previous, ScrollUp, ScrollDown, Confirm }

    internal static NavigationAction ResolveNavigation(bool next, bool previous, bool up, bool down, bool confirm)
    {
        if (next && previous) return NavigationAction.Ignore;
        if (next) return NavigationAction.Next;
        if (previous) return NavigationAction.Previous;
        if (up && down) return NavigationAction.Ignore;
        if (up) return NavigationAction.ScrollUp;
        if (down) return NavigationAction.ScrollDown;
        return confirm ? NavigationAction.Confirm : NavigationAction.None;
    }

    public static bool MaterialPanelOpen => ModContent.GetInstance<InscriptionUISystem>().IsOpen
        || ModContent.GetInstance<EndgameRouteUISystem>().IsOpen;

    internal static void CloseOtherMaterialPanel(bool openingRoutePanel)
    {
        if (openingRoutePanel) ModContent.GetInstance<InscriptionUISystem>().Close();
        else ModContent.GetInstance<EndgameRouteUISystem>().Close();
    }
}
