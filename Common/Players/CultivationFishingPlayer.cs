using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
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
        int crate = GetLocalCrate();
        if (crate != 0 && Main.rand.NextBool()) itemDrop = crate;
    }

    internal string GetLocalCrateGuidance()
    {
        int crate = GetLocalCrate();
        return crate == 0
            ? Language.GetTextValue("Mods.XianXia.FishingGuide.NoLocalCrate")
            : Language.GetTextValue("Mods.XianXia.FishingGuide.LocalCrate", Lang.GetItemNameValue(crate));
    }

    private int GetLocalCrate()
    {
        // Prefer the highest unlocked crate when biomes overlap.
        if (Allows(4) && Player.InModBiome<MoonboneAbyssBiome>()) return ModContent.ItemType<MoonboneFishingCrate>();
        if (Allows(3) && Player.InModBiome<FallenHeavenPalaceBiome>()) return ModContent.ItemType<HeavenFishingCrate>();
        if (Allows(2) && Player.InModBiome<TenThousandSectsRuinsBiome>()) return ModContent.ItemType<SectFishingCrate>();
        if (Allows(1) && Player.InModBiome<ThunderMarshCloudsBiome>()) return ModContent.ItemType<ThunderFishingCrate>();
        if (Allows(1) && Player.InModBiome<StarAbyssRiftBiome>()) return ModContent.ItemType<StarAbyssFishingCrate>();
        if (Player.InModBiome<SunkenFurnaceVeinBiome>()) return ModContent.ItemType<FurnaceFishingCrate>();
        if (Player.InModBiome<GreenwoodHerbGardenBiome>()) return ModContent.ItemType<GreenwoodFishingCrate>();
        if (Player.InModBiome<ShallowSpiritVeinsBiome>()) return ModContent.ItemType<SpiritVeinFishingCrate>();
        return 0;
    }
    private static bool Allows(int tier) => CultivationFishingRules.Allows(tier,
        Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord);
}
