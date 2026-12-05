using System.Collections.Generic;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;

namespace XianXia.Common.Systems;

public static class SpiritSummonRequirements
{
    public static string GetFailure(Player player, int projectileType, float slots, string worldLockReason = "")
    {
        if (player == null || !player.active || player.dead || player.noItems || player.CCed) return "Unavailable";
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
        Player player = Main.LocalPlayer;
        string failure = GetFailure(player, item.Item.shoot, slots, worldLockReason);
        const string prefix = "Mods.XianXia.SpiritSummon.";
        string text;
        if (failure == "SlotsFull")
            text = Language.GetTextValue(prefix + failure, slots, System.Math.Max(0f, player.maxMinions - player.slotsMinions));
        else if (failure.Length != 0)
            text = Language.GetTextValue(prefix + failure);
        else
        {
            int requiredMana = player.GetManaCost(item.Item);
            text = player.statMana < requiredMana
                ? Language.GetTextValue(prefix + "ManaShortage", player.statMana, requiredMana)
                : Language.GetTextValue(prefix + "Ready");
        }
        tooltips.Add(new TooltipLine(item.Mod, "SpiritSummonRequirement", text));
    }
}
