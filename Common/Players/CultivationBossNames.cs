namespace XianXia.Common.Players;

internal static class CultivationBossNames
{
    internal static string DisplayKey(string bossId)
    {
        string npc = bossId switch
        {
            "spirit_vein_wyrm" => "SpiritVeinWyrm",
            "garden_warden" => "GardenWarden",
            "black_furnace_iron_golem" => "BlackFurnaceIronGolem",
            "tribulation_cloud_avatar" => "TribulationCloudAvatar",
            "thunder_marsh_jiao" => "ThunderMarshJiao",
            "abyssal_star_womb" => "AbyssalStarWomb",
            "formless_sword_soul" => "FormlessSwordSoul",
            "greenwood_medicine_king_echo" => "GreenwoodMedicineKingEcho",
            "heaven_tablet_guardian" => "HeavenTabletGuardian",
            "broken_heaven_inspector" => "BrokenHeavenInspector",
            "moonbone_immortal" => "MoonboneImmortal",
            "old_heaven_dao_core" => "OldHeavenDaoCore",
            _ => ""
        };
        return npc.Length == 0 ? "" : $"Mods.XianXia.NPCs.{npc}.DisplayName";
    }
}
