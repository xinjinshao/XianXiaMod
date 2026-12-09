using System;
using System.Collections.Generic;
using System.Linq;
using Terraria;
using Terraria.GameContent.ItemDropRules;
using Terraria.Localization;
using Terraria.ModLoader;
using XianXia.Common.Items;
using XianXia.Content.Items.Materials;
using XianXia.Content.NPCs.Town;

namespace XianXia.Common.Systems;

public readonly record struct MaterialDropSource(int NpcType,string Enemy,string Biome,int Tier);

public class MaterialDropSources : ModSystem
{
    private readonly Dictionary<int,List<MaterialDropSource>> sources = new();
    private Dictionary<int,CultivationFishingCrate[]> fishingSources;
    private CultivationFishingCrate[] registeredCrates;
    private int[] spiritStoneVendors;
    private bool built;
    public override void OnWorldLoad() { sources.Clear(); built = false; }
    public override void OnWorldUnload() { sources.Clear(); built = false; }
    public override void Unload() { sources.Clear(); built = false; fishingSources = null; registeredCrates = null; spiritStoneVendors = null; }

    internal IReadOnlyList<int> SpiritStoneVendors()
    {
        if (spiritStoneVendors != null) return spiritStoneVendors;
        int stone = ModContent.ItemType<LowGradeSpiritStone>();
        var townTypes = Mod.GetContent<CultivationTownNPC>().Select(npc => npc.Type).ToHashSet();
        return spiritStoneVendors = NPCShopDatabase.AllShops.OfType<NPCShop>()
            .Where(shop => townTypes.Contains(shop.NpcType) && shop.Name == "Shop"
                && shop.Entries.Any(entry => !entry.Disabled && entry.Item.type == stone && !entry.Conditions.Any()))
            .Select(shop => shop.NpcType).Distinct().OrderBy(type => type).ToArray();
    }
    internal IReadOnlyList<CultivationFishingCrate> FishingForItem(int type)
    {
        registeredCrates ??= Mod.GetContent<CultivationFishingCrate>().ToArray();
        if (type == ModContent.ItemType<LowGradeSpiritStone>()) return registeredCrates;
        fishingSources ??= registeredCrates
            .GroupBy(crate => crate.BiomeMaterialType)
            .ToDictionary(group => group.Key, group => group.ToArray());
        return fishingSources.TryGetValue(type, out var result) ? result : Array.Empty<CultivationFishingCrate>();
    }

    internal IEnumerable<(string Key, string Text)> SpiritStoneSourceHints()
    {
        const string prefix = "Mods.XianXia.MaterialSources.";
        var crates = FishingForItem(ModContent.ItemType<LowGradeSpiritStone>());
        if (crates.Count > 0)
            yield return ("FishingStoneSource", Language.GetTextValue(prefix + "FishingStoneSource",
                CultivationFishingCrate.StoneMin, CultivationFishingCrate.StoneMax,
                crates.Count(crate => crate.CanRightClick()), crates.Count));
        yield return ("UndergroundChestStoneSource", UndergroundChestStoneHint());
        var vendors = SpiritStoneVendors();
        if (vendors.Count > 0)
            yield return ("ShopStoneSource", Language.GetTextValue(prefix + "ShopStoneSource",
                string.Join(", ", vendors.Select(Lang.GetNPCNameValue))));
    }

    internal static string UndergroundChestStoneHint() => Language.GetTextValue(
        "Mods.XianXia.MaterialSources.UndergroundChestStoneSource",
        SpiritChestSuppliesSystem.StoneMin, SpiritChestSuppliesSystem.StoneMax);

    public IReadOnlyList<MaterialDropSource> ForItem(int type)
    {
        if (!built && Main.ItemDropsDB != null) {
            foreach (ModNPC enemy in Mod.GetContent<ModNPC>().Where(n => EnemySpawnRules.RequiredTier(n.Name) >= 0)) {
                string biome = EnemySpawnRules.BiomeName(enemy.Name); if (biome.Length == 0) continue;
                var drops = new List<DropRateInfo>();
                foreach (IItemDropRule rule in Main.ItemDropsDB.GetRulesForNPCID(enemy.Type,false)) rule.ReportDroprates(drops,new DropRateInfoChainFeed(1f));
                foreach (int item in drops.Where(d => d.dropRate > 0).Select(d => d.itemId).Distinct()) {
                    if (!sources.TryGetValue(item,out var list)) sources[item] = list = new();
                    list.Add(new MaterialDropSource(enemy.Type,enemy.Name,biome,EnemySpawnRules.RequiredTier(enemy.Name)));
                }
            }
            built = true;
        }
        return sources.TryGetValue(type,out var result) ? result : Array.Empty<MaterialDropSource>();
    }
    public string Description(MaterialDropSource source)
    {
        bool unlocked = IsUnlocked(source);
        string biome = Mod.Find<ModBiome>(source.Biome).DisplayName.Value;
        return Language.GetTextValue("Mods.XianXia.MaterialSources.Source",Lang.GetNPCNameValue(source.NpcType),biome,
            Language.GetTextValue("Mods.XianXia.MaterialSources.Tier" + source.Tier),
            Language.GetTextValue("Mods.XianXia.MaterialSources." + (unlocked ? "Unlocked" : "Locked")));
    }

    internal static bool IsUnlocked(MaterialDropSource source) =>
        EnemySpawnRules.Allows(source.Enemy, Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord);
}
