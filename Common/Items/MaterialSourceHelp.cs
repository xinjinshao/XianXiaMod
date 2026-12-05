using System.Collections.Generic;
using System.Linq;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;
using XianXia.Common.Systems;
using XianXia.Content.Items.Materials;

namespace XianXia.Common.Items;

public class MaterialSourceHelp : GlobalItem
{
    public override bool AppliesToEntity(Item entity,bool lateInstantiation) => entity.ModItem?.Mod?.Name == "XianXia";
    public override void ModifyTooltips(Item item,List<TooltipLine> tooltips)
    {
        var catalog = ModContent.GetInstance<MaterialDropSources>(); var sources = catalog.ForItem(item.type);
        if (sources.Count > 0)
            tooltips.Add(new TooltipLine(Mod,"EnemySourceScope",Language.GetTextValue("Mods.XianXia.MaterialSources.Scope")));
        foreach (var source in sources) tooltips.Add(new TooltipLine(Mod,"EnemySource" + source.NpcType,catalog.Description(source)));
        foreach (var source in sources)
        {
            int wave = SpiritTideEnemies.FirstReinforcementWave(source.NpcType);
            if (wave > 0)
                tooltips.Add(new TooltipLine(Mod, "SpiritTideEnemySource" + source.NpcType,
                    Language.GetTextValue("Mods.XianXia.MaterialSources.SpiritTideEnemySource", Lang.GetNPCNameValue(source.NpcType), wave)));
        }
        var fishing = catalog.FishingForItem(item.type);
        if (item.type == ModContent.ItemType<LowGradeSpiritStone>())
        {
            if (fishing.Count > 0)
                tooltips.Add(new TooltipLine(Mod, "FishingStoneSource",
                    Language.GetTextValue("Mods.XianXia.MaterialSources.FishingStoneSource",
                        CultivationFishingCrate.StoneMin, CultivationFishingCrate.StoneMax,
                        fishing.Count(crate => crate.CanRightClick()), fishing.Count)));
            tooltips.Add(new TooltipLine(Mod, "UndergroundChestStoneSource",
                Language.GetTextValue("Mods.XianXia.MaterialSources.UndergroundChestStoneSource",
                    SpiritChestSuppliesSystem.StoneMin, SpiritChestSuppliesSystem.StoneMax)));
            var vendors = catalog.SpiritStoneVendors();
            if (vendors.Count > 0)
                tooltips.Add(new TooltipLine(Mod, "ShopStoneSource",
                    Language.GetTextValue("Mods.XianXia.MaterialSources.ShopStoneSource",
                        string.Join(", ", vendors.Select(type => Lang.GetNPCNameValue(type))))));
            return;
        }
        foreach (var crate in fishing)
            tooltips.Add(new TooltipLine(Mod, "FishingSource" + crate.Type,
                Language.GetTextValue("Mods.XianXia.MaterialSources.FishingSource",
                    Lang.GetItemNameValue(crate.Type), CultivationFishingCrate.MaterialMin, CultivationFishingCrate.MaterialMax,
                    crate.OpeningStatusText())));
    }
}
