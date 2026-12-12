using System.Collections.Generic;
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
        if (BreakthroughTooltip.UsesCompactCatalog(item) && !BreakthroughTooltip.ShowDetailedCatalog) return;
        int first = tooltips.Count;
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
        int tideReward = SpiritTideSystem.CompletionRewardStack(item.type);
        if (tideReward > 0)
            tooltips.Add(new TooltipLine(Mod, "SpiritTideCompletionSource",
                Language.GetTextValue("Mods.XianXia.MaterialSources.SpiritTideCompletionSource", tideReward)));
        if (item.type == ModContent.ItemType<LowGradeSpiritStone>())
        {
            foreach (var (key, text) in catalog.SpiritStoneSourceHints())
                tooltips.Add(new TooltipLine(Mod, key, text));
            return;
        }
        foreach (var crate in catalog.FishingForItem(item.type))
        {
            var biome = crate.CatchBiome();
            string key = biome == null ? "FishingSource"
                : CultivationFishingRules.AllowsHoney ? "HoneyFishingSourceAtBiome" : "FishingSourceAtBiome";
            tooltips.Add(new TooltipLine(Mod, "FishingSource" + crate.Type,
                Language.GetTextValue("Mods.XianXia.MaterialSources." + key,
                    Lang.GetItemNameValue(crate.Type), CultivationFishingCrate.MaterialMin, CultivationFishingCrate.MaterialMax,
                    crate.OpeningStatusText(), biome?.DisplayName.Value ?? "")));
        }
        if (BreakthroughTooltip.UsesCompactCatalog(item))
            BreakthroughTooltip.WrapCatalog(tooltips, first);
    }
}
