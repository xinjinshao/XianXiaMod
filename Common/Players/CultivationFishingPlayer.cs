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
        var (crate, _) = GetLocalCrate();
        if (crate != null && Main.rand.NextBool()) itemDrop = crate.Type;
    }

    internal string GetLocalCrateGuidance()
    {
        var (crate, biome) = GetLocalCrate();
        if (crate != null)
            return Language.GetTextValue(CultivationFishingRules.AllowsHoney
                ? "Mods.XianXia.FishingGuide.HoneyLocalCrate" : "Mods.XianXia.FishingGuide.LocalCrate", Lang.GetItemNameValue(crate.Type), biome.DisplayName.Value)
                + " " + crate.ContentsText();

        (crate, biome) = GetLocalCrate(includeLocked: true);
        return crate == null
            ? Language.GetTextValue("Mods.XianXia.FishingGuide.NoLocalCrate")
            : Language.GetTextValue("Mods.XianXia.FishingGuide.LockedLocalCrate", Lang.GetItemNameValue(crate.Type), biome.DisplayName.Value)
                + " " + crate.OpeningStatusText() + " " + crate.ContentsText();
    }

    private (CultivationFishingCrate Crate, ModBiome Biome) GetLocalCrate(bool includeLocked = false)
    {
        // Prefer the highest unlocked crate when biomes overlap.
        foreach (var (biome, crate) in CultivationFishingRules.CrateSites())
            if (Player.InModBiome(biome) && (includeLocked || crate.CanRightClick()))
                return (crate, biome);
        return default;
    }
}
