namespace Terraria.Localization {public record LocalizedText(string Key,string Value) { public LocalizedText WithFormatArgs(params object[] args) => new(Key, string.Format(Value, args)); }public static class Language {public static Dictionary<string,string> Values=new();public static string GetTextValue(string key, params object[] args) => string.Format(GetText(key).Value, args);public static LocalizedText GetText(string key)=>new(key,Values.GetValueOrDefault(key,key));}}
namespace Terraria.ModLoader {
public class LoggerStub {public List<string> Warnings=new(),Infos=new();public void Warn(string text)=>Warnings.Add(text);public void Info(string text)=>Infos.Add(text);}
public class Mod {public Version Version=new(2,2,4);public LoggerStub Logger=new();public List<object[]> Calls=new();public bool ThrowFirst,RejectFirst;public virtual object Call(params object[] args){Calls.Add(args);if(Calls.Count==1&&ThrowFirst)throw new InvalidOperationException("External API failure");return Calls.Count==1&&RejectFirst?"Failure":"Success";}}
public class ModSystem {public Mod Mod=new();public virtual void AddRecipes(){} public virtual void PostSetupContent(){}public virtual void Unload(){}
    public virtual void ClearWorld() { }
    public virtual void SaveWorldData(IO.TagCompound tag) { }
    public virtual void LoadWorldData(IO.TagCompound tag) { }
    public virtual void NetSend(BinaryWriter writer) { }
    public virtual void NetReceive(BinaryReader reader) { }
}
public class ModNPC{}public class ModItem{}
public static class ModLoader {public static Mod Checklist;public static bool TryGetMod(string name,out Mod mod){mod=name=="BossChecklist"?Checklist:null;return mod!=null;}}
public static class ModContent {public static XianXia.Common.Systems.XianXiaConfig Config=new();private static Dictionary<Type,int> ids=new();public static int Id(Type type){if(!ids.ContainsKey(type))ids[type]=100+ids.Count;return ids[type];}public static T GetInstance<T>()=>(T)(object)Config;public static int NPCType<T>() where T:ModNPC=>Id(typeof(T));public static int ItemType<T>() where T:ModItem=>Id(typeof(T));public static string Name(int id)=>ids.Single(p=>p.Value==id).Key.Name;}
}
namespace XianXia.Common.Systems {public class XianXiaConfig {public bool EnableSoftCompatibilityHooks=true;}}
namespace XianXia.Content.NPCs.Bosses {public class SpiritVeinWyrm : Terraria.ModLoader.ModNPC{}public class GardenWarden : Terraria.ModLoader.ModNPC{}public class BlackFurnaceIronGolem : Terraria.ModLoader.ModNPC{}public class TribulationCloudAvatar : Terraria.ModLoader.ModNPC{}public class ThunderMarshJiao : Terraria.ModLoader.ModNPC{}public class AbyssalStarWomb : Terraria.ModLoader.ModNPC{}public class FormlessSwordSoul : Terraria.ModLoader.ModNPC{}public class GreenwoodMedicineKingEcho : Terraria.ModLoader.ModNPC{}public class HeavenTabletGuardian : Terraria.ModLoader.ModNPC{}public class BrokenHeavenInspector : Terraria.ModLoader.ModNPC{}public class MoonboneImmortal : Terraria.ModLoader.ModNPC{}public class OldHeavenDaoCore : Terraria.ModLoader.ModNPC{}}
namespace XianXia.Content.Items.BossSummons {public class SpiritVeinIncense : Terraria.ModLoader.ModItem{}public class SummonGardenBrokenKey : Terraria.ModLoader.ModItem{}public class SummonOldFurnaceEmber : Terraria.ModLoader.ModItem{}public class SummonThunderCallingJade : Terraria.ModLoader.ModItem{}public class SummonThunderCallingJadeThunderMarshJiao : Terraria.ModLoader.ModItem{}public class SummonStarAbyssMembrane : Terraria.ModLoader.ModItem{}public class SummonSectTrialToken : Terraria.ModLoader.ModItem{}public class SummonSectTrialTokenGreenwoodMedicineKingEcho : Terraria.ModLoader.ModItem{}public class SummonHeavenTabletRubbing : Terraria.ModLoader.ModItem{}public class SummonHeavenTabletRubbingBrokenHeavenInspector : Terraria.ModLoader.ModItem{}public class SummonMoonboneRitualTalisman : Terraria.ModLoader.ModItem{}public class SummonMoonboneRitualTalismanOldHeavenDaoCore : Terraria.ModLoader.ModItem{}}
namespace XianXia.Content.Items.MasterRewards {public class SpiritVeinWyrmMonument : Terraria.ModLoader.ModItem{}public class GardenWardenMonument : Terraria.ModLoader.ModItem{}public class BlackFurnaceIronGolemMonument : Terraria.ModLoader.ModItem{}public class TribulationCloudAvatarMonument : Terraria.ModLoader.ModItem{}public class ThunderMarshJiaoMonument : Terraria.ModLoader.ModItem{}public class AbyssalStarWombMonument : Terraria.ModLoader.ModItem{}public class FormlessSwordSoulMonument : Terraria.ModLoader.ModItem{}public class GreenwoodMedicineKingEchoMonument : Terraria.ModLoader.ModItem{}public class HeavenTabletGuardianMonument : Terraria.ModLoader.ModItem{}public class BrokenHeavenInspectorMonument : Terraria.ModLoader.ModItem{}public class MoonboneImmortalMonument : Terraria.ModLoader.ModItem{}public class OldHeavenDaoCoreMonument : Terraria.ModLoader.ModItem{}}
namespace XianXia.Content.Items.HandGenerated {public class SpiritVeinWyrmTrophy : Terraria.ModLoader.ModItem{}public class GardenWardenMask : Terraria.ModLoader.ModItem{}public class BlackFurnaceIronGolemPet : Terraria.ModLoader.ModItem{}public class AbyssalStarWombLamp : Terraria.ModLoader.ModItem{}public class FormlessSwordSoulCostume : Terraria.ModLoader.ModItem{}public class SmallTabletPet : Terraria.ModLoader.ModItem{}public class InspectorMask : Terraria.ModLoader.ModItem{}}
namespace XianXia.Content.Items.HandGenerated
{
    public class TribulationCloudBottle : Terraria.ModLoader.ModItem { }
    public class ThunderMarshJiaoWing : Terraria.ModLoader.ModItem { }
    public class MoonboneImmortalWingAccessory : Terraria.ModLoader.ModItem { }
    public class SilentTabletDecoration : Terraria.ModLoader.ModItem { }
}

namespace Terraria
{
    public static class Main { public static int netMode; public static Recipe[] recipe = []; }
    public record Item(int type, int Stack) { public int stack = Stack; }
    public class Recipe
    {
        public static int numRecipes;
        public static List<Recipe> Registered = new();
        public static Recipe Create(int type) => new() { createItem = new Item(type, 1) };
        public Recipe AddIngredient(int type, int stack) { requiredItem.Add(new Item(type, stack)); return this; }
        public Recipe AddIngredient<T>(int stack) where T : ModLoader.ModItem => AddIngredient(ModLoader.ModContent.ItemType<T>(), stack);
        public Recipe AddTile(int type) { requiredTile.Add(type); return this; }
        public void Register() => Registered.Add(this);
        public bool Disabled;
        public Item createItem;
        public List<Item> requiredItem = new();
        public List<int> requiredTile = new();
        public List<object> Conditions = new();
        public bool ProcessGroupsForText(int type, out string group) { group = null; return false; }
    }
    public static class NetMessage { public static void SendData(int type) { } }
}
namespace Terraria.ID
{
    public static class NetmodeID { public const int MultiplayerClient = 1, Server = 2; }
    public static class MessageID { public const int WorldData = 7; }
}
namespace Terraria.ModLoader.IO
{
    public class TagCompound : Dictionary<string, object>
    {
        public bool GetBool(string key) => this.GetValueOrDefault(key) is true;
        public int GetInt(string key) => this.GetValueOrDefault(key) is int value ? value : 0;
        public IList<T> GetList<T>(string key) => this.GetValueOrDefault(key) as IList<T> ?? Array.Empty<T>();
    }
}

namespace Terraria.ID { public static class TileID { public const int WorkBenches = 18, DemonAltar = 26; } }

namespace Terraria.ID { public static class ItemID { public const int Cloud = 751; } }
namespace XianXia.Content.Items.Materials
{
    public class GardenBrokenKey : Terraria.ModLoader.ModItem { }
    public class GreenwoodRoot : Terraria.ModLoader.ModItem { }
    public class OldFurnaceEmber : Terraria.ModLoader.ModItem { }
    public class FurnaceSlagIron : Terraria.ModLoader.ModItem { }
    public class ThunderCallingJade : Terraria.ModLoader.ModItem { }
    public class SpiritGel : Terraria.ModLoader.ModItem { }
    public class LowGradeSpiritStone : Terraria.ModLoader.ModItem { }
    public class StarAbyssMembrane : Terraria.ModLoader.ModItem { }
    public class StarEclipseCrystal : Terraria.ModLoader.ModItem { }
    public class HeavenTabletRubbing : Terraria.ModLoader.ModItem { }
    public class HeavenDaoFragment : Terraria.ModLoader.ModItem { }
    public class MoonboneRitualTalisman : Terraria.ModLoader.ModItem { }
    public class Moonbone : Terraria.ModLoader.ModItem { }
}
