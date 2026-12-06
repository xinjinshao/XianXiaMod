using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using XianXia.Common.Items;
using XianXia.Content.Biomes;
using XianXia.Content.Items.Fishing;

namespace XianXia.Common.Players;

public class CultivationFishingPlayer : ModPlayer
{
    public override void CatchFish(FishingAttempt attempt, ref int itemDrop, ref int npcSpawn,
        ref AdvancedPopupRequest sonar, ref Vector2 sonarPosition)
    {
        if (!Player.active || Player.dead || itemDrop <= 0 || itemDrop >= ItemID.Count || npcSpawn > 0 || attempt.inLava
            || attempt.inHoney || !attempt.crate || !attempt.rare || attempt.veryrare || attempt.legendary)
            return;
        if (!ItemID.Sets.IsFishingCrate[itemDrop] || itemDrop is ItemID.GoldenCrate or ItemID.GoldenCrateHard)
            return;
        var crate = GetLocalCrate();
        if (crate != null && Main.rand.NextBool()) itemDrop = crate.Type;
    }

    internal string GetLocalCrateGuidance()
    {
        var crate = GetLocalCrate();
        if (crate != null)
            return Language.GetTextValue("Mods.XianXia.FishingGuide.LocalCrate", Lang.GetItemNameValue(crate.Type)) + " " + crate.ContentsText();

        crate = GetLocalCrate(includeLocked: true);
        return crate == null
            ? Language.GetTextValue("Mods.XianXia.FishingGuide.NoLocalCrate")
            : Language.GetTextValue("Mods.XianXia.FishingGuide.LockedLocalCrate", Lang.GetItemNameValue(crate.Type)) + " " + crate.OpeningStatusText();
    }

    private CultivationFishingCrate GetLocalCrate(bool includeLocked = false)
    {
        // Prefer the highest unlocked crate when biomes overlap.
        return LocalCrate<MoonboneAbyssBiome, MoonboneFishingCrate>(includeLocked)
            ?? LocalCrate<FallenHeavenPalaceBiome, HeavenFishingCrate>(includeLocked)
            ?? LocalCrate<TenThousandSectsRuinsBiome, SectFishingCrate>(includeLocked)
            ?? LocalCrate<ThunderMarshCloudsBiome, ThunderFishingCrate>(includeLocked)
            ?? LocalCrate<StarAbyssRiftBiome, StarAbyssFishingCrate>(includeLocked)
            ?? LocalCrate<SunkenFurnaceVeinBiome, FurnaceFishingCrate>(includeLocked)
            ?? LocalCrate<GreenwoodHerbGardenBiome, GreenwoodFishingCrate>(includeLocked)
            ?? LocalCrate<ShallowSpiritVeinsBiome, SpiritVeinFishingCrate>(includeLocked);
    }

    private CultivationFishingCrate LocalCrate<TBiome, TCrate>(bool includeLocked)
        where TBiome : ModBiome
        where TCrate : CultivationFishingCrate, new()
    {
        if (!Player.InModBiome<TBiome>())
            return null;

        var crate = ModContent.GetInstance<TCrate>();
        return includeLocked || crate.CanRightClick() ? crate : null;
    }
}
