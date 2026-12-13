namespace Microsoft.Xna.Framework {
 public struct Rectangle {}
 public record struct Vector2(float X,float Y) {
  public static Vector2 Zero=>new(0,0); public static Vector2 UnitY=>new(0,1); public Vector2 RotatedBy(double angle)=>new((float)(X*Math.Cos(angle)-Y*Math.Sin(angle)),(float)(X*Math.Sin(angle)+Y*Math.Cos(angle))); public float ToRotation()=>MathF.Atan2(Y,X);
  public float LengthSquared()=>X*X+Y*Y;
  public float Length()=>MathF.Sqrt(LengthSquared());
  public Vector2 SafeNormalize(Vector2 fallback)=>LengthSquared()>0?this/MathF.Sqrt(LengthSquared()):fallback;
  public static float DistanceSquared(Vector2 a,Vector2 b)=>(a-b).LengthSquared();
  public static Vector2 operator +(Vector2 a,Vector2 b)=>new(a.X+b.X,a.Y+b.Y);
  public static Vector2 operator -(Vector2 a,Vector2 b)=>new(a.X-b.X,a.Y-b.Y);
  public static Vector2 operator *(Vector2 a,float b)=>new(a.X*b,a.Y*b);
  public static Vector2 operator /(Vector2 a,float b)=>new(a.X/b,a.Y/b);
 }
}
namespace Terraria {
 using Microsoft.Xna.Framework;
 public static class Main {
  public static int myPlayer=0,netMode,maxPlayers=2,maxNPCs=4,maxProjectiles=8;
  public static bool dedServ,hardMode; public static RandomStub rand=new();
  public static bool[] projPet=new bool[16],buffNoSave=new bool[16],buffNoTimeDisplay=new bool[16],vanityPet=new bool[16];
  public static int[] projFrames=new int[16];
  public static Player[] player=new Player[2]; public static Player LocalPlayer => player[myPlayer];
  public static NPC[] npc=Enumerable.Range(0,4).Select(_=>new NPC()).ToArray();
  public static Projectile[] projectile=Enumerable.Range(0,8).Select(_=>new Projectile()).ToArray();
  public static IEnumerable<NPC> ActiveNPCs=>npc.Where(n=>n.active);
  public static IEnumerable<Projectile> ActiveProjectiles=>projectile.Where(p=>p.active);
 }
 public class Player {
  public bool active=true,dead,ghost,noItems,CCed,HasMinionAttackTargetNPC;
  public int whoAmI,direction=1,MinionAttackTargetNPC,maxMinions=1,itemTime,statMana;
  public float manaCost=1f;
  public int GetManaCost(Item item)=>(int)(item.mana*manaCost);
  public object GetSource_Buff(int index)=>null;
  public float slotsMinions; public float SummonBonus; public ref float GetDamage(object damage)=>ref SummonBonus;
  public Vector2 Center,velocity;
  public int[] ownedProjectileCounts=new int[16],buffTime=new int[16];
  public bool Buff;
  public bool HasBuff(int type)=>Buff;
  public void AddBuff(int type,int time){Buff=true;buffTime[0]=time;}
  public void DelBuff(int index){Buff=false;buffTime[index]=0;}
  public XianXia.Common.Players.XianXiaPlayer State=new();
  public T GetModPlayer<T>() where T:new()=>typeof(T)==typeof(XianXia.Common.Players.XianXiaPlayer)?(T)(object)State:new T();
  public bool TryGetModPlayer<T>(out T value) where T:new(){value=GetModPlayer<T>();return true;}
 }
 public class NPC {
  public static bool downedPlantBoss,downedGolemBoss,downedMoonlord; public bool active,chaseable=true; public struct HitInfo {} public int LastBuff,BuffDuration; public void AddBuff(int buff,int duration){LastBuff=buff;BuffDuration=duration;}
  public Vector2 Center,position,velocity; public int life=100;
  public int width=20,height=20;
  public bool CanBeChasedBy(object source)=>active&&chaseable;
 }
 public class Projectile {
  public int owner,type,width,height,penetrate,timeLeft,localNPCHitCooldown,originalDamage,damage,spriteDirection;
  public int frame,frameCounter;
  public bool active,friendly,hostile,hide,minion,tileCollide,ignoreWater,usesLocalNPCImmunity,netUpdate,netImportant;
  public float minionSlots,rotation; public float[] ai=new float[2]; public object GetSource_FromAI()=>null;
  public object DamageType;
  public Vector2 Center,position,velocity;
  public void Kill()=>active=false;
  public static bool AllowSpawn=true; public static int SpawnCalls,SpawnBudget=-1;
  public static int NewProjectile(object source,Vector2 position,Vector2 velocity,int type,int damage,float knockback,int owner){
   SpawnCalls++; if(SpawnBudget==0)return Main.maxProjectiles; if(SpawnBudget>0)SpawnBudget--;
   int index=Array.FindIndex(Main.projectile,p=>!p.active);if(!AllowSpawn||index<0)return Main.maxProjectiles;
   Main.projectile[index]=new Projectile {active=true,Center=position,velocity=velocity,type=type,damage=damage,owner=owner};return index;
  }
 }
 public class Item {
  public int width,height,maxStack,value,rare,damage,mana,useStyle,useTime,useAnimation,buffType,shoot,ResearchUnlockCount;
  public bool accessory,noMelee;
  public object DamageType;
  public void DefaultToVanitypet(int projectile,int buff){shoot=projectile;buffType=buff;maxStack=1;}
  public static int buyPrice(int gold=0)=>gold;
 }
 public static class Collision { public static bool Visible=true; public static bool CanHitLine(Vector2 a,int b,int c,Vector2 d,int e,int f)=>Visible; }
 public static class Lighting {public static int Calls;public static void AddLight(Vector2 a,float b,float c,float d)=>Calls++;}
 public class Condition {public static Condition Hardmode=new(),DownedPlantera=new(),DownedGolem=new(),DownedMoonLord=new();}
 public class Recipe {public Recipe AddCondition(Condition condition)=>this;public Recipe AddIngredient<T>(int count=1)=>this;public Recipe AddIngredient(int type,int count=1)=>this;public Recipe AddTile(int type)=>this;public void Register(){} }
}
namespace Terraria.ModLoader {
 public static class DamageClass {public static object Summon=new(),Ranged=new();}
 public static class ModContent {public static int ProjectileType<T>()=>typeof(T).Name switch {"FurnaceAshSpirit"=>3,"StarAbyssSpirit"=>4,"ContractSpiritBolt"=>5,"NascentSoulSpirit"=>6,"CelestialPuppetSpirit"=>7,"ArchivedSoulSpirit"=>8,_=>1};public static int BuffType<T>()=>typeof(T).Name switch {"FurnaceAshSpiritBuff"=>3,"StarAbyssSpiritBuff"=>4,"NascentSoulSpiritBuff"=>6,"CelestialPuppetSpiritBuff"=>7,"ArchivedSoulSpiritBuff"=>8,_=>2};public static int TileType<T>()=>3;}
 public class ModProjectile {
  public int Type=1;public Terraria.Projectile Projectile=new(){active=true};public virtual string Texture=>"";
  public virtual void OnSpawn(Terraria.DataStructures.IEntitySource source){} public virtual void SendExtraAI(System.IO.BinaryWriter writer){} public virtual void ReceiveExtraAI(System.IO.BinaryReader reader){}
  public virtual void SetStaticDefaults(){}public virtual void SetDefaults(){}public virtual bool MinionContactDamage()=>false;public virtual bool? CanCutTiles()=>null;public virtual bool? CanDamage()=>null;public virtual bool? CanHitNPC(Terraria.NPC target)=>null;public virtual void AI(){} public virtual void OnHitNPC(Terraria.NPC target,Terraria.NPC.HitInfo hit,int damageDone){}
 }
 public class ModBuff {public int Type=2;public virtual string Texture=>"";public virtual void SetStaticDefaults(){}public virtual void Update(Terraria.Player player,ref int index){} }
 public class ModItem {
  public int Type=1;public Terraria.Item Item=new();public virtual void SetStaticDefaults(){}public virtual void SetDefaults(){}
  public object Mod => null; public virtual void ModifyTooltips(System.Collections.Generic.List<TooltipLine> tips){}
  public virtual void UpdateAccessory(Terraria.Player p,bool hide){}public virtual bool CanUseItem(Terraria.Player p)=>true;
  public virtual bool Shoot(Terraria.Player p,Terraria.DataStructures.EntitySource_ItemUse_WithAmmo s,Microsoft.Xna.Framework.Vector2 position,Microsoft.Xna.Framework.Vector2 velocity,int type,int damage,float knockback)=>true;
  public virtual void UseStyle(Terraria.Player player,Microsoft.Xna.Framework.Rectangle frame){}
  public virtual void AddRecipes(){}public Terraria.Recipe CreateRecipe()=>new();
 }
}
namespace Terraria.ID {
 public static class ProjectileID {public static class Sets {public static bool[] MinionShot=new bool[16],MinionTargettingFeature=new bool[16],MinionSacrificable=new bool[16],CultistIsResistantTo=new bool[16];}}
 public static class ItemID {public const int FallenStar=1;public static class Sets {public static float[] StaffMinionSlotsRequired=new float[16];}}
 public static class ItemRarityID {public const int Blue=1,Orange=2,Yellow=3,LightRed=4,Lime=5,Red=6;}
 public static class ItemUseStyleID {public const int HoldUp=1;}
}
namespace Terraria.DataStructures {public interface IEntitySource{} public class EntitySource_Misc:IEntitySource{} public class EntitySource_ItemUse_WithAmmo{}}
namespace XianXia.Common.Players {public class XianXiaPlayer{public long ArtifactOwnerSession=1;public int spiritualEnergyRegenBonus; public float spiritualEnergyCostMultiplier=1;}}
namespace XianXia.Content.Items.Materials {public class LowGradeSpiritStone{}}
namespace XianXia.Content.Tiles.Stations {public class ArtifactForgeTile{}}

namespace Terraria {
 public class RandomStub {public int Calls;public bool NextBool(int value){Calls++;return true;}}
 public static class Dust {public static void NewDust(Microsoft.Xna.Framework.Vector2 position,int width,int height,int type,float Scale=1){}}
}
namespace Terraria.ID {public static class BuffID {public const int OnFire3=1;} public static class DustID {public const int GemEmerald=1;}}
namespace XianXia.Content.Items.Materials {public class OldFurnaceEmber{} public class FurnaceSlagIron{} public class StarAbyssMembrane{} public class StarEclipseCrystal{}}
namespace XianXia.Content.Tiles.Stations {public class StarPatternCauldronTile{}}

namespace XianXia.Content.Items.HandGenerated {public class BrokenSwordIntent{} public class TornScrollPage{} public class HeavenTabletSeal{} public class ArchiveRemnantLight{}}
namespace XianXia.Content.Items.Materials {public class HeavenDaoFragment{} public class Moonbone{}}
namespace XianXia.Content.Tiles.Stations {public class SectTrialAltarTile{} public class HeavenFireFurnaceTile{} public class DaoSeveringAltarTile{}}

namespace Terraria.ID {public static class NetmodeID {public const int SinglePlayer=0,MultiplayerClient=1,Server=2;}}

namespace Terraria.ModLoader { public class TooltipLine { public string Name,Text; public TooltipLine(object mod,string name,string text){Name=name;Text=text;} } }
namespace Terraria.Localization {
 public static class Language {
  public static object[] LastArguments { get; private set; } = Array.Empty<object>();
  public static string GetTextValue(string key, params object[] args) { LastArguments = args; return key; }
 }
}
