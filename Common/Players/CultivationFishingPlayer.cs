using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using XianXia.Common.Items;
using XianXia.Common.Systems;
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
        if ((includeLocked || Allows(4)) && Player.InModBiome<MoonboneAbyssBiome>()) return ModContent.GetInstance<MoonboneFishingCrate>();
        if ((includeLocked || Allows(3)) && Player.InModBiome<FallenHeavenPalaceBiome>()) return ModContent.GetInstance<HeavenFishingCrate>();
        if ((includeLocked || Allows(2)) && Player.InModBiome<TenThousandSectsRuinsBiome>()) return ModContent.GetInstance<SectFishingCrate>();
        if ((includeLocked || Allows(1)) && Player.InModBiome<ThunderMarshCloudsBiome>()) return ModContent.GetInstance<ThunderFishingCrate>();
        if ((includeLocked || Allows(1)) && Player.InModBiome<StarAbyssRiftBiome>()) return ModContent.GetInstance<StarAbyssFishingCrate>();
        if (Player.InModBiome<SunkenFurnaceVeinBiome>()) return ModContent.GetInstance<FurnaceFishingCrate>();
        if (Player.InModBiome<GreenwoodHerbGardenBiome>()) return ModContent.GetInstance<GreenwoodFishingCrate>();
        if (Player.InModBiome<ShallowSpiritVeinsBiome>()) return ModContent.GetInstance<SpiritVeinFishingCrate>();
        return null;
    }
    private static bool Allows(int tier) => CultivationFishingRules.Allows(tier,
        Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord);
}
