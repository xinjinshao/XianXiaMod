namespace Microsoft.Xna.Framework {public struct Vector2 {} public readonly record struct Color(byte R, byte G, byte B);}
namespace Terraria.DataStructures {public struct FishingAttempt {public bool inLava,inHoney,crate,rare,veryrare,legendary;}}
namespace Terraria {
public static class Lang {public static string GetItemNameValue(int type)=>$"Item {type}";}
public struct AdvancedPopupRequest {}
public class Player {public bool active=true,dead,ghost;public HashSet<Type> Biomes=new();public bool InModBiome(Terraria.ModLoader.ModBiome biome)=>Biomes.Contains(biome.GetType());}
public class NPC {public static bool downedPlantBoss,downedGolemBoss,downedMoonlord;}
public class RandomStub {public bool Result=true;public int Calls;public bool NextBool(){Calls++;return Result;}}
public static class Main {public static bool hardMode,notTheBeesWorld;public static RandomStub rand=new();}
public class Item {public const int CommonMaxStack=9999;public int ResearchUnlockCount,width,height,maxStack,value,rare;public bool consumable;public static int buyPrice(int silver)=>silver*100;}
}
namespace Terraria.ID {public static class ItemID {public const int WorkBench=36,WoodenCrate=2334,WoodenCrateHard=3979,GoldenCrate=2336,GoldenCrateHard=3981,Count=4000;public static class Sets {public static bool[] IsFishingCrate=new bool[5000],IsFishingCrateHardmode=new bool[5000];}}public static class ItemRarityID {public const int Green=2,LightRed=4;}}
namespace Terraria.GameContent.ItemDropRules {
 public struct DropAttemptInfo {}
 public interface IItemDropRuleCondition {bool CanDrop(DropAttemptInfo info);bool CanShowItemDropInUI();string GetConditionDescription();}
 public record Rule(int Item,int Denominator,int Min,int Max,IItemDropRuleCondition Condition=null);
 public static class ItemDropRule {
  public static Rule Common(int item,int chance=1,int min=1,int max=1)=>new(item,chance,min,max);
  public static Rule ByCondition(IItemDropRuleCondition condition,int item,int chance=1,int min=1,int max=1)=>new(item,chance,min,max,condition);
 }
}
namespace Terraria.ModLoader {
public class ModPlayer {public Terraria.Player Player=new();public virtual void CatchFish(Terraria.DataStructures.FishingAttempt a,ref int item,ref int npc,ref Terraria.AdvancedPopupRequest sonar,ref Microsoft.Xna.Framework.Vector2 pos){}}
public class TooltipLine {public string Text; public Microsoft.Xna.Framework.Color? OverrideColor; public TooltipLine(object mod,string name,string text){Text=text;}}
public class ModItem {public object Mod; public virtual void ModifyTooltips(List<TooltipLine> tooltips){} public Terraria.Item Item=new();public int Type=>ModContent.Id(GetType());public virtual string Texture=>"";public virtual void SetStaticDefaults(){}public virtual void SetDefaults(){}public virtual bool CanRightClick()=>false;public virtual void ModifyItemLoot(ItemLoot l){}}
public class ItemLoot {public List<Terraria.GameContent.ItemDropRules.Rule> Rules=new();public void Add(Terraria.GameContent.ItemDropRules.Rule r)=>Rules.Add(r);}
public static class ModContent {private static Dictionary<Type,int> ids=new();public static int Id(Type t){if(!ids.ContainsKey(t))ids[t]=Terraria.ID.ItemID.Count+ids.Count;return ids[t];}public static int ItemType<T>()=>Id(typeof(T));public static T GetInstance<T>() where T:new()=>Instance<T>.Value;private static class Instance<T> where T:new(){public static readonly T Value=new();}}
}
namespace Terraria.ModLoader { public abstract class ModBiome { public Terraria.Localization.LocalizedText DisplayName => new(Terraria.Localization.Language.GetTextValue("Biome." + GetType().Name)); } }
namespace XianXia.Content.Biomes
{
    public class ShallowSpiritVeinsBiome : Terraria.ModLoader.ModBiome {}
    public class GreenwoodHerbGardenBiome : Terraria.ModLoader.ModBiome {}
    public class SunkenFurnaceVeinBiome : Terraria.ModLoader.ModBiome {}
    public class StarAbyssRiftBiome : Terraria.ModLoader.ModBiome {}
    public class ThunderMarshCloudsBiome : Terraria.ModLoader.ModBiome {}
    public class TenThousandSectsRuinsBiome : Terraria.ModLoader.ModBiome {}
    public class FallenHeavenPalaceBiome : Terraria.ModLoader.ModBiome {}
    public class MoonboneAbyssBiome : Terraria.ModLoader.ModBiome {}
}
namespace XianXia.Content.Items.Materials {public class LowGradeSpiritStone{}public class SpiritGel{}public class GreenwoodRoot{}public class FurnaceSlagIron{}public class StarAbyssMembrane{public Terraria.ModLoader.TooltipLine CraftingHint() => new(null, "CraftingHint", "");}public class SectTrialToken{}public class HeavenTabletRubbing{}}
namespace XianXia.Content.Items.HandGenerated {public class ThunderPatternFeather{public Terraria.ModLoader.TooltipLine CraftingHint() => new(null, "CraftingHint", "");}public class ColdMoonDust{}}

namespace Terraria.Localization {public record LocalizedText(string Value); public static class Language {public static Dictionary<string,string> Text=new(); public static string GetTextValue(string key,params object[] args)=>string.Format(Text[key],args);}}

namespace Terraria.ModLoader
{
    public static class ItemLocalizationStub
    {
        public static Terraria.Localization.LocalizedText GetLocalization(this ModItem item, string key) => new(key);
        public static string Format(this Terraria.Localization.LocalizedText text, params object[] args) =>
            string.Format(text.Value, args);
    }
}

namespace XianXia.Content.Items.Consumables
{
    public class QiDrawingTalisman { public const int SpiritStoneCost = 3, SpiritGelCost = 2; }
}

namespace XianXia.Content.Items.BossSummons
{
    public class SummonSectTrialToken { }
    public class SummonSectTrialTokenGreenwoodMedicineKingEcho { }
    public class SummonHeavenTabletRubbing { }
    public class SummonHeavenTabletRubbingBrokenHeavenInspector { }
}

namespace XianXia.Content.Items.Materials
{
    public class FoundationPill
    {
        public Terraria.ModLoader.TooltipLine FishingRecipeHint() => new(null, "FoundationFishingRecipe", "");
    }
}

namespace XianXia.Common.Players
{
    public static class CultivationStatusText
    {
        public static string MoonboneConversionHint() => "";
    }
}
