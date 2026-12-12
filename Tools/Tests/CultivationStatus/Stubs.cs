namespace XianXia.Common.Players {
 public class XianXiaPlayer { public enum TribulationKind { None, Minor, HeartDemon, HeavenTablet, DaoSevering } public TribulationKind tribulationKind; public CultivationStage cultivationStage; public int spiritualEnergy,maxSpiritualEnergy,spiritPressure,tribulationTimer,tribulationWeakness; public bool Cleared,discoveredSpiritualEnergy; public bool CanRetryTribulation()=>CultivationRules.CanRetry(cultivationStage,tribulationTimer,Cleared); }
}
namespace Terraria.Localization {
 public static class Language {
  public static System.Text.Json.JsonElement Root, GuideRoot;
  public static string NpcPrefix;
  public static string GetTextValue(string key,params object[] args){if(key.StartsWith("Mods.XianXia.NPCs.")||key.StartsWith("Mods.XianXia.Items."))return NpcPrefix+key.Split('.')[3];var value=key.StartsWith("Mods.XianXia.BreakthroughGuide.")?GuideRoot:Root;foreach(var part in key.Split('.'))value=value.GetProperty(part);return string.Format(value.GetString(),args);}
 }
}
namespace Terraria.ID { public static class ItemID { public const int StoneBlock=3, FallenStar=75, WorkBench=36; } }
namespace Terraria
{
 public static class Lang
 {
  public static string GetItemNameValue(int type) => Localization.Language.NpcPrefix + (type switch
  {
   1001 => "GreenwoodRoot",
   1002 => "SectTrialToken",
   _ => type.ToString()
  });

  public static string GetNPCNameValue(int type) => Localization.Language.NpcPrefix + (type switch
  {
   1 => "HerbSectApprentice",
   2 => "ArchiveScrollSpirit",
   3 => "FallenHeavenMessenger",
   _ => throw new System.ArgumentOutOfRangeException(nameof(type))
  });
 }
}

namespace Terraria.ModLoader
{
 public static class ModContent
 {
  public static T GetInstance<T>() => System.Activator.CreateInstance<T>();
 }

 public class ModTile
 {
  public (string Value, string Key) GetLocalization(string key) =>
   (Terraria.Localization.Language.NpcPrefix + GetType().Name, key);
 }
}

namespace XianXia.Content.NPCs.Town
{
 using XianXia.Common.Players;

 public abstract class CultivationTownNPC
 {
  public abstract int Type { get; }
  public abstract (CultivationStage? Stage, int Item, string Boss) MoveInRequirements { get; }
 }

 public class HerbSectApprentice : CultivationTownNPC
 {
  public override int Type => 1;
  public override (CultivationStage? Stage, int Item, string Boss) MoveInRequirements =>
   (CultivationStage.QiAwakening, 1001, null);
 }

 public class ArchiveScrollSpirit : CultivationTownNPC
 {
  public override int Type => 2;
  public override (CultivationStage? Stage, int Item, string Boss) MoveInRequirements =>
   (CultivationStage.GoldenCore, 1002, null);
 }

 public class FallenHeavenMessenger : CultivationTownNPC
 {
  public override int Type => 3;
  public override (CultivationStage? Stage, int Item, string Boss) MoveInRequirements =>
   (CultivationStage.NascentSoul, 0, "heaven_tablet_guardian");
 }
}

namespace XianXia.Content.Tiles
{
 public class StarAbyssCrystalTile : Terraria.ModLoader.ModTile { }
 public class FallenHeavenJadeTile : Terraria.ModLoader.ModTile { }
 public class MoonboneTile : Terraria.ModLoader.ModTile { }
}

namespace XianXia.Common.Players
{
 public static class CultivationBossNames
 {
  public static string DisplayKey(string boss) => boss == "heaven_tablet_guardian"
   ? "Mods.XianXia.NPCs.HeavenTabletGuardian.DisplayName"
   : throw new System.ArgumentOutOfRangeException(nameof(boss));
 }
}

namespace XianXia.Content.Items.Materials { public class Moonbone { public const int ColdMoonDustCost = 2; } }

namespace XianXia.Content.Items.Consumables {public class QiDrawingTalisman{public const int SpiritStoneCost=3,SpiritGelCost=2;}}

namespace XianXia.Content.Biomes {public class ShallowSpiritVeinsBiome{public const int RequiredTiles=40;}public class GreenwoodHerbGardenBiome{public const int RequiredTiles=120;}}
namespace XianXia.Content.Items.Construction {public class SpiritVeinBiomeBlock{public const int BlocksPerCraft=40;}}
namespace XianXia.Content.Biomes {public class SunkenFurnaceVeinBiome{public const int RequiredTiles=120;}}
namespace XianXia.Content.Biomes {public class StarAbyssRiftBiome{public const int RequiredTiles=140;}}
namespace XianXia.Content.Biomes {public class TenThousandSectsRuinsBiome{public const int RequiredTiles=180;}}
namespace XianXia.Content.Biomes {public class FallenHeavenPalaceBiome{public const int RequiredTiles=160;}}
namespace XianXia.Content.Biomes {public class MoonboneAbyssBiome{public const int RequiredTiles=200;}}
namespace XianXia.Content.Biomes {public class ThunderMarshCloudsBiome{public const int RequiredTiles=100;}}

namespace XianXia.Content.Items.Materials {public class QiCondensingPill {public const int GreenwoodRootCost=3,SpiritStoneCost=5;}public class FoundationPill{public const int GreenwoodRootCost=4,FurnaceSlagCost=4,SpiritStoneCost=10,CoreRecipeStoneCost=6;}}
