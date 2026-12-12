using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using XianXia.Common.Items;
using XianXia.Common.Systems;
using XianXia.Content.Items.Fishing;

namespace XianXia.Common.Players;

public class CultivationFishingPlayer : ModPlayer
{
    public override void CatchFish(FishingAttempt attempt, ref int itemDrop, ref int npcSpawn,
        ref AdvancedPopupRequest sonar, ref Vector2 sonarPosition)
    {
        if (!Player.active || Player.dead || Player.ghost || itemDrop <= 0 || itemDrop >= ItemID.Count || npcSpawn > 0 || attempt.inLava
            || (attempt.inHoney && !CultivationFishingRules.AllowsHoney) || !attempt.crate || attempt.veryrare || attempt.legendary)
            return;
        if (!ItemID.Sets.IsFishingCrate[itemDrop] || itemDrop is ItemID.GoldenCrate or ItemID.GoldenCrateHard)
            return;
        var (crate, _) = CurrentCrateSite();
        bool starterWoodenCrate = crate is SpiritVeinFishingCrate or GreenwoodFishingCrate
            && itemDrop is ItemID.WoodenCrate or ItemID.WoodenCrateHard;
        if (crate != null && (attempt.rare || starterWoodenCrate) && Main.rand.NextBool()) itemDrop = crate.Type;
    }

    internal (CultivationFishingCrate Crate, ModBiome Biome) CurrentCrateSite() => GetLocalCrate(out _, out _);

    internal string GetLocalCrateGuidance()
    {
        var (crate, biome) = GetLocalCrate(out var locked, out var highest);
        static string LockedHint((CultivationFishingCrate Crate, ModBiome Biome) site) =>
            Language.GetTextValue("Mods.XianXia.FishingGuide.LockedLocalCrate",
                Lang.GetItemNameValue(site.Crate.Type), site.Biome.DisplayName.Value)
            + " " + site.Crate.OpeningStatusText();
        static string NextHint((CultivationFishingCrate Crate, ModBiome Biome) site) =>
            Language.GetTextValue("Mods.XianXia.FishingGuide.NextLocalCrate",
                Lang.GetItemNameValue(site.Crate.Type), site.Biome.DisplayName.Value, site.Crate.RequirementsText());

        if (crate == null)
        {
            if (locked.Crate == null)
                return Language.GetTextValue("Mods.XianXia.FishingGuide.NoLocalCrate");

            string preview = LockedHint(highest) + " " + highest.Crate.ContentsText();
            if (highest.Crate == locked.Crate) return preview + " " + highest.Crate.RequirementsText();
            return preview + "\n" + NextHint(locked);
        }

        string available = Language.GetTextValue(CultivationFishingRules.AllowsHoney
            ? "Mods.XianXia.FishingGuide.HoneyLocalCrate" : "Mods.XianXia.FishingGuide.LocalCrate",
            Lang.GetItemNameValue(crate.Type), biome.DisplayName.Value) + " " + crate.ContentsText();
        return locked.Crate == null ? available : available + "\n" + NextHint(locked);
    }

    private (CultivationFishingCrate Crate, ModBiome Biome) GetLocalCrate(
        out (CultivationFishingCrate Crate, ModBiome Biome) locked,
        out (CultivationFishingCrate Crate, ModBiome Biome) highest)
    {
        locked = highest = default;
        foreach (var (biome, crate) in CultivationFishingRules.CrateSites())
        {
            if (!Player.InModBiome(biome)) continue;
            if (crate.CanRightClick()) return (crate, biome);
            if (highest.Crate == null) highest = (crate, biome);
            // Keep the first site at each tier so the hint matches the catch after unlocking.
            if (locked.Crate == null || crate.ProgressionTier < locked.Crate.ProgressionTier)
                locked = (crate, biome);
        }
        return default;
    }
}
