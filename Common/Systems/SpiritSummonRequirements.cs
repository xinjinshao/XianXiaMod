using System.Collections.Generic;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;

namespace XianXia.Common.Systems;

public static class SpiritSummonRequirements
{
    public static string GetFailure(Player player, int projectileType, float slots, string worldLockReason = "")
    {
        if (player == null || !player.active || player.dead || player.ghost || player.noItems || player.CCed) return "Unavailable";
        if (worldLockReason.Length != 0) return worldLockReason;
        foreach (Projectile projectile in Main.ActiveProjectiles)
            if (projectile.owner == player.whoAmI && projectile.type == projectileType) return "AlreadySummoned";
        if (player.slotsMinions + slots > player.maxMinions) return "SlotsFull";
        for (int i = 0; i < Main.maxProjectiles; i++) if (!Main.projectile[i].active) return "";
        return "ProjectilesFull";
    }

    public static void AddTooltip(ModItem item, List<TooltipLine> tooltips, float slots, string worldLockReason = "")
    {
        if (Main.myPlayer < 0 || Main.myPlayer >= Main.maxPlayers) return;
        string text = Describe(Main.LocalPlayer, item.Item, slots, worldLockReason, includeReady: true);
        tooltips.Add(new TooltipLine(item.Mod, "SpiritSummonRequirement", text));
    }

    internal static string Describe(Player player, Item item, float slots, string worldLockReason = "", bool includeReady = false)
    {
        string failure = GetFailure(player, item.shoot, slots, worldLockReason);
        const string prefix = "Mods.XianXia.SpiritSummon.";
        if (failure == "SlotsFull")
            return Language.GetTextValue(prefix + failure, slots, System.Math.Max(0f, player.maxMinions - player.slotsMinions));
        if (failure.Length != 0)
            return Language.GetTextValue(prefix + failure);
        int requiredMana = player.GetManaCost(item);
        if (player.statMana < requiredMana)
            return Language.GetTextValue(prefix + "ManaShortage", player.statMana, requiredMana);
        return includeReady ? Language.GetTextValue(prefix + "Ready") : "";
    }
}
