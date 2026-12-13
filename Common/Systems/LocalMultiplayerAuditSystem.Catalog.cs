using System.IO;
using System.Linq;
using Terraria;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.GameContent;
using Microsoft.Xna.Framework.Graphics;
using XianXia.Common.Items;
using XianXia.Common.Players;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private int catalogIndex, catalogTicks;
    private string catalogSnapshot;
    private Item[] catalogEarnedBags;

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
        var bags = Mod.GetContent<CultivationBossBag>().OrderBy(b => b.Name, System.StringComparer.Ordinal).ToArray();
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
            if (File.Exists(Path.Combine(Main.SavePath, "earned-catalog.enabled")))
            {
                catalogEarnedBags = new Item[bags.Length];
                for (int i = 0; i < bags.Length; i++)
                {
                    var earned = inventory.Where(item => item.type == bags[i].Type).ToArray();
                    if (earned.Length != 1 || earned[0].stack != 2)
                    {
                        FailWipe($"Expected two actually earned bags on {role}: {bags[i].Name}");
                        return;
                    }
                    catalogEarnedBags[i] = earned[0];
                }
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
        if (catalogEquipmentItem != null && !CheckCatalogEquipment(Main.LocalPlayer)) return;
        if (catalogTicks > 0 && ++catalogTicks < 20) return;
        if (catalogTicks > 0) catalogIndex++;
        catalogTicks = 0;
        if (catalogIndex == bags.Length) return;
        if (!Main.mouseItem.IsAir) { FailWipe("catalog cursor"); return; }
        // Both characters are disposable. Reset slots between rolls to isolate shared materials.
        for (int i = 0; i < 50; i++) inventory[i] = new Item();
        var bag = bags[catalogIndex];
        inventory[0] = catalogEarnedBags?[catalogIndex] ?? new Item(bag.Type, 1);
        if (catalogEarnedBags != null)
        {
            Main.instance.LoadItem(bag.Type);
            string path = $"XianXia/Content/Items/TreasureBags/{bag.Name}";
            if (!ReferenceEquals(TextureAssets.Item[bag.Type].Value, ModContent.Request<Texture2D>(path).Value))
            {
                FailWipe($"Unexpected earned bag icon on {role}: {bag.Name}");
                return;
            }
        }
        RightClickAuditInventorySlot(inventory, 0);
        var tag = new TagCompound();
        Main.LocalPlayer.GetModPlayer<BossBagRewardPlayer>().SaveData(tag);
        bool consumed = catalogEarnedBags == null ? !Main.LocalPlayer.HasItem(bag.Type)
            : inventory[0].type == bag.Type && inventory[0].stack == 1;
        if (!consumed || tag.ContainsKey("pendingBossBagRewards"))
        {
            FailWipe($"unconsumed bag or overflow {bag.Name}");
            return;
        }
        if (inventory.Any(item => !item.IsAir && item.ModItem is MasterBossMonument)
            || Main.item.Any(item => item.active && item.ModItem is MasterBossMonument))
        {
            FailWipe($"Unexpected Master monument from {bag.Name} on {role}");
            return;
        }
        if (catalogEarnedBags != null)
        {
            // The unopened half stays in the earned bag array while rewards are isolated across rolls.
            catalogEarnedBags[catalogIndex] = inventory[0];
            inventory[0] = new Item();
        }
        catalogSnapshot = CatalogInventory();
        Report($"Loopback catalog roll {role} {bag.Name} {catalogSnapshot}");
        if (File.Exists(Path.Combine(Main.SavePath, "catalog-equipment.enabled")))
        {
            catalogEquipmentItem = inventory.Single(item => item.ModItem is ExpertBossAccessory);
            catalogEquipmentTicks = 0;
        }
        catalogTicks = 1;
    }
}
