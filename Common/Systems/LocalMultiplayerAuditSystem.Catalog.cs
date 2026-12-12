using System.IO;
using System.Linq;
using Terraria;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using XianXia.Common.Items;
using XianXia.Common.Players;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private int catalogIndex, catalogTicks;
    private string catalogSnapshot;

    private static string CatalogInventory() => string.Join(",", Main.LocalPlayer.inventory
        .Where(i => !i.IsAir && i.ModItem?.Mod.Name == "XianXia")
        .GroupBy(i => i.ModItem.Name).OrderBy(g => g.Key).Select(g => $"{g.Key}={g.Sum(i => i.stack)}"));

    private void CheckCatalog()
    {
        if (Main.player.Take(2).Any(p => !p.active || p.dead))
        {
            if (catalogSnapshot != null) FailWipe("catalog lost peer");
            return;
        }
        var inventory = Main.LocalPlayer.inventory;
        if (catalogSnapshot == null)
        {
            if (++stable < 30) return;
            var file = Main.ActivePlayerFileData;
            if (file.IsCloudSave || file.Player != Main.LocalPlayer || role is not ("Reader0" or "Reader1")
                || Path.GetFullPath(file.Path) != Path.GetFullPath(Path.Combine(Main.SavePath, "Players", role + ".plr")))
            {
                FailWipe("unexpected catalog character");
                return;
            }
            catalogSnapshot = CatalogInventory();
            Report($"Loopback catalog ready {role}");
        }
        if (CatalogInventory() != catalogSnapshot)
        {
            FailWipe($"unexpected inventory change {role} at {catalogIndex}");
            return;
        }
        if (!File.Exists(Path.Combine(Main.SavePath, "catalog-open.enabled"))) return;
        var bags = Mod.GetContent<CultivationBossBag>().OrderBy(b => b.Name, System.StringComparer.Ordinal).ToArray();
        if (catalogIndex == bags.Length)
        {
            if (++catalogTicks == 60) Report($"Loopback catalog done {role} count={catalogIndex}");
            if (catalogTicks >= 60 && File.Exists(Path.Combine(Main.SavePath, "catalog-finish.enabled")))
            {
                Report($"Loopback catalog isolated {role}");
                role = null;
            }
            return;
        }
        if (catalogTicks > 0 && ++catalogTicks < 20) return;
        if (catalogTicks > 0) catalogIndex++;
        catalogTicks = 0;
        if (catalogIndex == bags.Length) return;
        if (!Main.mouseItem.IsAir) { FailWipe("catalog cursor"); return; }
        // Both characters are disposable. Reset slots between rolls to isolate shared materials.
        for (int i = 0; i < 50; i++) inventory[i] = new Item();
        var bag = bags[catalogIndex];
        inventory[0] = new Item(bag.Type, 1);
        RightClickAuditInventorySlot(inventory, 0);
        var tag = new TagCompound();
        Main.LocalPlayer.GetModPlayer<BossBagRewardPlayer>().SaveData(tag);
        if (Main.LocalPlayer.HasItem(bag.Type) || tag.ContainsKey("pendingBossBagRewards"))
        {
            FailWipe($"unconsumed bag or overflow {bag.Name}");
            return;
        }
        catalogSnapshot = CatalogInventory();
        Report($"Loopback catalog roll {role} {bag.Name} {catalogSnapshot}");
        catalogTicks = 1;
    }
}
