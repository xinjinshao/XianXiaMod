using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using XianXia.Common.Players;
using XianXia.Content.Biomes;

namespace XianXia.Common.Systems;

public static class BossSummonRules
{
    public static bool CanUseGeneratedBossSummon(Player player, string bossId)
    {
        string worldFailure = Common.Players.CultivationRules.GetWorldFailure(
            Common.Players.CultivationRules.GetBossWorldStage(bossId), Main.hardMode,
            NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord);
        if (worldFailure.Length > 0)
        {
            BossSummonTransactions.ReportEligibilityFailure(player, NetworkText.FromKey($"Mods.XianXia.Progression.{worldFailure}"));
            return false;
        }
        var site = RequiredSite(bossId);
        if (site != null && !IsSummonSiteActive(player, site))
        {
            BossSummonTransactions.ReportEligibilityFailure(player, NetworkText.FromKey("Mods.XianXia.Progression.BossSummonSiteRequired",
                NetworkText.FromKey(site.DisplayName.Key)));

            return false;
        }

        if (RequiresNight(bossId) && Main.dayTime)
        {
            BossSummonTransactions.ReportEligibilityFailure(player, NetworkText.FromKey("Mods.XianXia.Progression.BossSummonNightRequired"));
            return false;
        }

        return true;
    }

    private static bool IsSummonSiteActive(Player player, ModBiome site)
    {
        if (Main.netMode != NetmodeID.Server)
            return Main.netMode == NetmodeID.MultiplayerClient && player.whoAmI == Main.myPlayer
                ? site.IsBiomeActive(player) : player.InModBiome(site);

        // The scene flag can still describe the arena before its last block was placed or mined.
        player.GetModPlayer<ServerBiomePlayer>().InvalidateScan();
        return site.IsBiomeActive(player);
    }

    private static ModBiome RequiredSite(string bossId) =>
        bossId switch
        {
            "garden_warden" or "greenwood_medicine_king_echo" => ModContent.GetInstance<GreenwoodHerbGardenBiome>(),
            "black_furnace_iron_golem" => ModContent.GetInstance<SunkenFurnaceVeinBiome>(),
            "tribulation_cloud_avatar" or "thunder_marsh_jiao" => ModContent.GetInstance<ThunderMarshCloudsBiome>(),
            "abyssal_star_womb" => ModContent.GetInstance<StarAbyssRiftBiome>(),
            "formless_sword_soul" => ModContent.GetInstance<TenThousandSectsRuinsBiome>(),
            "heaven_tablet_guardian" or "broken_heaven_inspector" => ModContent.GetInstance<FallenHeavenPalaceBiome>(),
            "moonbone_immortal" or "old_heaven_dao_core" => ModContent.GetInstance<MoonboneAbyssBiome>(),
            _ => null,
        };

    private static bool RequiresNight(string bossId)
    {
        return bossId is "abyssal_star_womb" or "moonbone_immortal" or "old_heaven_dao_core";
    }
}
