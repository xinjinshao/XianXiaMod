using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using XianXia.Common.Items;
using XianXia.Common.Systems;

namespace XianXia.Common.Players;

public class CultivationFishingPlayer : ModPlayer
{
    public override void CatchFish(FishingAttempt attempt, ref int itemDrop, ref int npcSpawn,
        ref AdvancedPopupRequest sonar, ref Vector2 sonarPosition)
    {
        if (!Player.active || Player.dead || itemDrop <= 0 || itemDrop >= ItemID.Count || npcSpawn > 0 || attempt.inLava
            || (attempt.inHoney && !CultivationFishingRules.AllowsHoney) || !attempt.crate || !attempt.rare || attempt.veryrare || attempt.legendary)
            return;
        if (!ItemID.Sets.IsFishingCrate[itemDrop] || itemDrop is ItemID.GoldenCrate or ItemID.GoldenCrateHard)
            return;
        var (crate, _) = GetLocalCrate(out _);
        if (crate != null && Main.rand.NextBool()) itemDrop = crate.Type;
    }

    internal string GetLocalCrateGuidance()
    {
        var (crate, biome) = GetLocalCrate(out var locked);
        string LockedHint() => Language.GetTextValue("Mods.XianXia.FishingGuide.LockedLocalCrate",
            Lang.GetItemNameValue(locked.Crate.Type), locked.Biome.DisplayName.Value)
            + " " + locked.Crate.OpeningStatusText();

        if (crate == null)
            return locked.Crate == null
                ? Language.GetTextValue("Mods.XianXia.FishingGuide.NoLocalCrate")
                : LockedHint() + " " + locked.Crate.ContentsText();

        string available = Language.GetTextValue(CultivationFishingRules.AllowsHoney
            ? "Mods.XianXia.FishingGuide.HoneyLocalCrate" : "Mods.XianXia.FishingGuide.LocalCrate",
            Lang.GetItemNameValue(crate.Type), biome.DisplayName.Value) + " " + crate.ContentsText();
        return locked.Crate == null ? available : available + "\n" + LockedHint();
    }

    private (CultivationFishingCrate Crate, ModBiome Biome) GetLocalCrate(
        out (CultivationFishingCrate Crate, ModBiome Biome) locked)
    {
        locked = default;
        (CultivationFishingCrate Crate, ModBiome Biome) highest = default;
        foreach (var (biome, crate) in CultivationFishingRules.CrateSites())
        {
            if (!Player.InModBiome(biome)) continue;
            if (crate.CanRightClick()) return (crate, biome);
            if (highest.Crate == null) highest = (crate, biome);
            // Keep the first site at each tier so the hint matches the catch after unlocking.
            if (locked.Crate == null || crate.ProgressionTier < locked.Crate.ProgressionTier)
                locked = (crate, biome);
        }
        // With no eligible catch, preserve the full preview of the highest local crate.
        locked = highest;
        return default;
    }
}
