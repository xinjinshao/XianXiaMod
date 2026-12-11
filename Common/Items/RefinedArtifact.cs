using System.Collections.Generic;
using System.IO;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using XianXia.Common.Systems;

namespace XianXia.Common.Items;

public class RefinedArtifact : GlobalItem
{
    public override bool InstancePerEntity => true;
    public byte Level { get; private set; }
    public bool Awakened { get; private set; }
    public DownedBossSystem.EndgameRoute DaoRoute { get; private set; }
    public static bool IsSample(Item item) => SupportsRefinement(item)
        && item.ModItem.Name is "CloudpiercerFlyingSword" or "GreenwoodArrayPlate";
    public static bool SupportsDaoTransformation(Item item) => IsSample(item) || SupportsRefinement(item) && item.ModItem.Name is "MoonboneDharmaSword" or "FormlessSwordWheel" or "BlackFurnaceWarhammer" or "ThunderPatternSwordCase" or "HeavenTabletWardSeal" or "CinnabarTalismanFlameItem" or "WoodgrainFlyingSword" or "SpiritwoodCrossbow" or "StarEclipseArbalest" or "BrokenHeavenDecree" or "ArchiveStarCodex" or "StarCalamityMechanismCase" or "SectMechanismCrossbow" or "HeavenLawArbalest" or "ThunderTalismanArrayPlate" or "GreenwoodMedicineCauldron" or "TalismanCrossbow";
    public static string AwakeningTooltipKey(Item item, bool awakened) => "Mods.XianXia.Refinement." + (item.ModItem.Name switch { "TalismanCrossbow" => awakened ? "TalismanCrossbowAwakened" : "TalismanCrossbowDormant", "WoodgrainFlyingSword" => awakened ? "WoodgrainAwakened" : "WoodgrainDormant", "SpiritwoodCrossbow" => awakened ? "SpiritwoodAwakened" : "SpiritwoodDormant", "ArchiveStarCodex" => awakened ? "CodexAwakened" : "CodexDormant", "StarCalamityMechanismCase" => awakened ? "CalamityCaseAwakened" : "CalamityCaseDormant", "HeavenLawArbalest" => awakened ? "HeavenLawAwakened" : "HeavenLawDormant", "SectMechanismCrossbow" => awakened ? "SectCrossbowAwakened" : "SectCrossbowDormant", "GreenwoodMedicineCauldron" => awakened ? "MedicineCauldronAwakened" : "MedicineCauldronDormant", "BrokenHeavenDecree" => awakened ? "DecreeAwakened" : "DecreeDormant", "ThunderTalismanArrayPlate" => awakened ? "ThunderArrayAwakened" : "ThunderArrayDormant", "StarEclipseArbalest" => awakened ? "ArbalestAwakened" : "ArbalestDormant", "CinnabarTalismanFlameItem" => awakened ? "FlameAwakened" : "FlameDormant", "HeavenTabletWardSeal" => awakened ? "WardAwakened" : "WardDormant", "MoonboneDharmaSword" => awakened ? "MoonAwakened" : "MoonDormant", "FormlessSwordWheel" => awakened ? "WheelAwakened" : "WheelDormant", "BlackFurnaceWarhammer" => awakened ? "HammerAwakened" : "HammerDormant", "ThunderPatternSwordCase" => awakened ? "ThunderCaseAwakened" : "ThunderCaseDormant", _ => awakened ? "Awakened" : "Unawakened" });
    public static string DaoTooltipKey(Item item) => item.ModItem.Name switch { "MoonboneDharmaSword" => "Mods.XianXia.DaoArtifacts.MoonTooltip", "FormlessSwordWheel" => "Mods.XianXia.DaoArtifacts.WheelTooltip", "BlackFurnaceWarhammer" => "Mods.XianXia.DaoArtifacts.HammerTooltip", "ThunderPatternSwordCase" => "Mods.XianXia.DaoArtifacts.ThunderTooltip", "HeavenTabletWardSeal" => "Mods.XianXia.DaoArtifacts.WardTooltip", "SectMechanismCrossbow" => "Mods.XianXia.DaoArtifacts.SectCrossbowTooltip", "TalismanCrossbow" => "Mods.XianXia.DaoArtifacts.TalismanCrossbowTooltip", "GreenwoodMedicineCauldron" => "Mods.XianXia.DaoArtifacts.MedicineCauldronTooltip", "ThunderTalismanArrayPlate" => "Mods.XianXia.DaoArtifacts.ThunderArrayTooltip", "HeavenLawArbalest" => "Mods.XianXia.DaoArtifacts.HeavenLawTooltip", "StarCalamityMechanismCase" => "Mods.XianXia.DaoArtifacts.CalamityCaseTooltip", "ArchiveStarCodex" => "Mods.XianXia.DaoArtifacts.CodexTooltip", "BrokenHeavenDecree" => "Mods.XianXia.DaoArtifacts.DecreeTooltip", "StarEclipseArbalest" => "Mods.XianXia.DaoArtifacts.ArbalestTooltip", "SpiritwoodCrossbow" => "Mods.XianXia.DaoArtifacts.SpiritwoodTooltip", "WoodgrainFlyingSword" => "Mods.XianXia.DaoArtifacts.WoodgrainTooltip", "CinnabarTalismanFlameItem" => "Mods.XianXia.DaoArtifacts.FlameTooltip", _ => "Mods.XianXia.DaoArtifacts.Tooltip" };
    public static bool SupportsAwakening(Item item) => IsSample(item) || SupportsRefinement(item) && item.ModItem.Name is "HeavenTabletWardSeal" or "MoonboneDharmaSword" or "FormlessSwordWheel" or "BlackFurnaceWarhammer" or "ThunderPatternSwordCase" or "CinnabarTalismanFlameItem" or "StarEclipseArbalest" or "ThunderTalismanArrayPlate" or "BrokenHeavenDecree" or "GreenwoodMedicineCauldron" or "SectMechanismCrossbow" or "HeavenLawArbalest" or "StarCalamityMechanismCase" or "ArchiveStarCodex" or "WoodgrainFlyingSword" or "SpiritwoodCrossbow" or "TalismanCrossbow";
    public static bool SupportsRefinement(Item item) => item != null && InscribedEquipment.IsEligible(item)
        && !item.accessory && item.damage > 0;
    public override bool AppliesToEntity(Item entity, bool lateInstantiation) => SupportsRefinement(entity);
    public static byte GetLevel(Item item) => SupportsRefinement(item) ? item.GetGlobalItem<RefinedArtifact>().Level : (byte)0;
    public static bool IsAwakened(Item item) => SupportsAwakening(item) && item.GetGlobalItem<RefinedArtifact>().Awakened;
    public void SetLevel(int level) { Level = RefinementRules.Normalize(level); if (Level != 3) { Awakened = false; DaoRoute = DownedBossSystem.EndgameRoute.None; } }
    public static DownedBossSystem.EndgameRoute GetDaoRoute(Item item) => SupportsDaoTransformation(item) ? item.GetGlobalItem<RefinedArtifact>().DaoRoute : DownedBossSystem.EndgameRoute.None;
    public static DownedBossSystem.EndgameRoute ActiveDaoRoute(Item item) => GetDaoRoute(item) == DownedBossSystem.ChosenRoute
        && DownedBossSystem.DownedBosses.Contains("old_heaven_dao_core") ? GetDaoRoute(item) : DownedBossSystem.EndgameRoute.None;
    public bool TryTransform(DownedBossSystem.EndgameRoute route)
    {
        if (Level != 3 || !Awakened || DaoRoute != DownedBossSystem.EndgameRoute.None || DaoArtifactRules.Normalize((int)route) == DownedBossSystem.EndgameRoute.None) return false;
        DaoRoute = route; return true;
    }
    public bool TryAwaken() { if (Level != 3 || Awakened) return false; Awakened = true; return true; }
    public override void SaveData(Item item, TagCompound tag)
    {
        if (Level == 0) return;
        tag["refinementVersion"] = 3; tag["refinement"] = (int)Level;
        tag["awakened"] = SupportsAwakening(item) && Awakened;
        tag["daoRoute"] = SupportsDaoTransformation(item) ? (int)DaoRoute : 0;
    }
    public override void LoadData(Item item, TagCompound tag)
    {
        SetLevel(tag.ReadInteger("refinement"));
        Awakened = SupportsAwakening(item) && Level == 3 && tag.ReadFlag("awakened");
        DaoRoute = SupportsDaoTransformation(item) && Awakened
            ? DaoArtifactRules.Normalize(tag.ReadInteger("daoRoute"))
            : DownedBossSystem.EndgameRoute.None;
    }
    public override void NetSend(Item item, BinaryWriter writer) { writer.Write(Level); writer.Write(SupportsAwakening(item) && Awakened); writer.Write(SupportsDaoTransformation(item) ? (byte)DaoRoute : (byte)0); }
    public override void NetReceive(Item item, BinaryReader reader)
    {
        byte level = reader.ReadByte(); bool awakened = reader.ReadBoolean(); byte route = reader.ReadByte();
        SetLevel(level); Awakened = SupportsAwakening(item) && Level == 3 && awakened;
        DaoRoute = SupportsDaoTransformation(item) && Awakened ? DaoArtifactRules.Normalize(route) : DownedBossSystem.EndgameRoute.None;
    }
    public override void ModifyWeaponDamage(Item item, Player player, ref StatModifier damage)
    {
        damage += RefinementRules.DamageBonus(Level);
        var route = ActiveDaoRoute(item);
        if (route != DownedBossSystem.EndgameRoute.None) {
            damage.Base += item.damage * (DaoArtifactRules.DamageScale(item.ModItem.Name) - 1f);
            damage += DaoArtifactRules.ExtraDamage(route);
        }
    }
    public override void ModifyTooltips(Item item, List<TooltipLine> tooltips)
    {
        tooltips.Add(new TooltipLine(Mod, "Refinement", Language.GetTextValue("Mods.XianXia.Refinement.Tooltip", Level, RefinementRules.MaximumLevel, Level * 4)));
        if (!SupportsAwakening(item)) {
            tooltips.Add(new TooltipLine(Mod, "BasicArtifact", Language.GetTextValue("Mods.XianXia.Refinement.BasicArtifact")));
            return;
        }
        tooltips.Add(new TooltipLine(Mod, "ArtifactAwakening", Language.GetTextValue(AwakeningTooltipKey(item, Awakened))));
        if (DaoRoute != DownedBossSystem.EndgameRoute.None)
            tooltips.Add(new TooltipLine(Mod, "DaoTransformation", Language.GetTextValue(DaoTooltipKey(item), Language.GetTextValue(EndgameRouteTransactions.NameKey(DaoRoute)))));
    }
}
