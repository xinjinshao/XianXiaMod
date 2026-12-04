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
        var fishing = catalog.FishingForItem(item.type);
        if (item.type == ModContent.ItemType<LowGradeSpiritStone>() && fishing.Count > 0)
        {
            tooltips.Add(new TooltipLine(Mod, "FishingStoneSource",
                Language.GetTextValue("Mods.XianXia.MaterialSources.FishingStoneSource",
                    CultivationFishingCrate.StoneMin, CultivationFishingCrate.StoneMax,
                    fishing.Count(crate => crate.CanRightClick()), fishing.Count)));
            return;
        }
        foreach (var crate in fishing)
            tooltips.Add(new TooltipLine(Mod, "FishingSource" + crate.Type,
                Language.GetTextValue("Mods.XianXia.MaterialSources.FishingSource",
                    Lang.GetItemNameValue(crate.Type), CultivationFishingCrate.MaterialMin, CultivationFishingCrate.MaterialMax,
                    crate.OpeningStatusText())));
    }
}
