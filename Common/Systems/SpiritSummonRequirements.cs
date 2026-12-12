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
        if (HasOwnedSpirit(player, projectileType)) return "AlreadySummoned";
        if (GetOccupiedSlots(player) + slots > player.maxMinions) return "SlotsFull";
        for (int i = 0; i < Main.maxProjectiles; i++) if (!Main.projectile[i].active) return "";
        return "ProjectilesFull";
    }

    internal static bool HasOwnedSpirit(Player player, int projectileType)
    {
        foreach (Projectile projectile in Main.ActiveProjectiles)
            if (projectile.owner == player.whoAmI && projectile.type == projectileType) return true;
        return false;
    }

    internal static bool ShouldMaintainBuff(Player player, int projectileType) =>
        !player.dead && !player.ghost && (player.ownedProjectileCounts[projectileType] > 0
            || HasOwnedSpirit(player, projectileType));

    private static float GetOccupiedSlots(Player player)
    {
        // Item use can be checked before Terraria rebuilds the player's cached slot count.
        float activeSlots = 0f;
        foreach (Projectile projectile in Main.ActiveProjectiles)
            if (projectile.owner == player.whoAmI && projectile.minion && projectile.minionSlots > 0f)
                activeSlots += projectile.minionSlots;
        return System.Math.Max(player.slotsMinions, activeSlots);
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
            return Language.GetTextValue(prefix + failure, slots, System.Math.Max(0f, player.maxMinions - GetOccupiedSlots(player)));
        if (failure.Length != 0)
            return Language.GetTextValue(prefix + failure);
        int requiredMana = player.GetManaCost(item);
        if (player.statMana < requiredMana)
            return Language.GetTextValue(prefix + "ManaShortage", player.statMana, requiredMana);
        return includeReady ? Language.GetTextValue(prefix + "Ready", requiredMana, slots) : "";
    }
}
