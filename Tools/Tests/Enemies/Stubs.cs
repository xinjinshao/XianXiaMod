namespace Microsoft.Xna.Framework { public struct Color{public static Color OrangeRed=>new();}
public struct Vector2(float x,float y) { public float X=x,Y=y; public float ToRotation()=>MathF.Atan2(Y,X);public float LengthSquared()=>X*X+Y*Y;public static float DistanceSquared(Vector2 a,Vector2 b){var v=a-b;return v.LengthSquared();}public static float Distance(Vector2 a,Vector2 b){var v=a-b;return MathF.Sqrt(v.X*v.X+v.Y*v.Y);} public static Vector2 operator +(Vector2 a,Vector2 b)=>new(a.X+b.X,a.Y+b.Y); public Vector2 RotatedBy(float a)=>new(X*MathF.Cos(a)-Y*MathF.Sin(a),X*MathF.Sin(a)+Y*MathF.Cos(a));public static Vector2 Zero=>new(0,0);public static Vector2 UnitX=>new(1,0);public static Vector2 UnitY=>new(0,1); public Vector2 SafeNormalize(Vector2 fallback){float length=MathF.Sqrt(X*X+Y*Y);return length>0?new(X/length,Y/length):fallback;} public static Vector2 operator -(Vector2 a,Vector2 b)=>new(a.X-b.X,a.Y-b.Y); public static Vector2 operator *(Vector2 a,float n)=>new(a.X*n,a.Y*n);
 public static bool operator ==(Vector2 a, Vector2 b) => a.X == b.X && a.Y == b.Y;
 public static bool operator !=(Vector2 a, Vector2 b) => !(a == b);
 public override bool Equals(object obj) => obj is Vector2 other && this == other;
 public override int GetHashCode() => HashCode.Combine(X, Y);
}
}
namespace Terraria {
public static class Main {public static int maxTilesX=1000,maxTilesY=500;public static NPC[] npc=Array.Empty<NPC>();public static IEnumerable<NPC> ActiveNPCs=>npc.Where(n=>n.active);public static RandomStub rand=new();public static bool dedServ;public static IEnumerable<Player> ActivePlayers=>player.Where(p=>p.active);public static int netMode,maxPlayers=2;public static Player[] player=[new(),new()];public static bool hardMode;public static int[] npcFrameCount=new int[100];}
public class Player {public struct HurtInfo {}public Microsoft.Xna.Framework.Vector2 velocity;public int Buffs,whoAmI;public int[] buffType=new int[400],buffTime=new int[400];
public int width=20,height=42;
public Microsoft.Xna.Framework.Vector2 position=>Center-new Microsoft.Xna.Framework.Vector2(width/2f,height/2f);
public int FindBuffIndex(int type)=>buffTime[type]>0?type:-1;
public void AddBuff(int type,int time){Buffs++;buffType[type]=type;buffTime[type]=Math.Max(buffTime[type],time);}public bool active=true,dead,ghost;public Microsoft.Xna.Framework.Vector2 Center;public bool InModBiome<T>()=>true;}
public class NPC {
public static (DataStructures.EntitySource_SpawnNPC Source, int X, int Y, int Type) LastNaturalSpawn;
public static int NewNPC(DataStructures.EntitySource_SpawnNPC source, int x, int y, int type)
{
    LastNaturalSpawn = (source, x, y, type);
    return 19;
}
private readonly XianXia.Common.Systems.HeartDemonStats heartDemon = new();private readonly XianXia.Common.Systems.SpiritTideEnemies tide = new();
public T GetGlobalNPC<T>()=>typeof(T)==typeof(XianXia.Common.Systems.SpiritTideEnemies)?(T)(object)tide:(T)(object)heartDemon;public bool active=true;public int whoAmI,type;public bool justHit,collideX,collideY;public struct HitInfo {public int HitDirection;} public int defDamage;public static bool downedPlantBoss,downedGolemBoss,downedMoonlord;public bool noGravity;public int life=1;public int width,height,lifeMax,damage,defense,aiStyle,target;public float value,knockBackResist;public object HitSound,DeathSound;public bool netUpdate;public float rotation;public float[] ai=new float[4];public float[] localAI=new float[4];public Microsoft.Xna.Framework.Vector2 velocity,Center,position;public object GetSource_FromAI()=>null;public int TargetCalls;public void TargetClosest(bool face){TargetCalls++;target=255;for(int i=0;i<Main.maxPlayers;i++)if(Main.player[i].active&&!Main.player[i].dead){target=i;break;}}}
public class Projectile {public int owner;public static Microsoft.Xna.Framework.Vector2 LastPosition,LastVelocity;public static int Spawns,LastDamage;public static int NewProjectile(object source,Microsoft.Xna.Framework.Vector2 position,Microsoft.Xna.Framework.Vector2 velocity,int type,int damage,float knockback){LastPosition=position;LastVelocity=velocity;LastDamage=damage;Spawns++;return 0;}}
}
namespace XianXia.Common.Systems {public class SpiritTideEnemies { public bool CanAttack = true; } public class HeartDemonStats {public bool IsHeartDemon;public Terraria.Player Owner;public bool TryGetLivingOwner(Terraria.NPC npc,out Terraria.Player target){target=Owner;return target!=null&&target.active&&!target.dead;}}}
namespace Terraria.ID {public static class NetmodeID {public const int MultiplayerClient=1,Server=2;}public static class NPCAIStyleID {public const int Fighter=3,Bat=14,Slime=1;}public static class NPCID {public const int Zombie=3,CaveBat=49,BlueSlime=1;}public static class SoundID {public static object NPCHit1=new(),NPCDeath1=new(),NPCDeath4=new();}}
namespace Terraria.ModLoader {public class ModNPC {public Terraria.NPC NPC=new();public int Type,AIType;public virtual void SetStaticDefaults(){}public virtual void SendExtraAI(System.IO.BinaryWriter writer){}public virtual void ReceiveExtraAI(System.IO.BinaryReader reader){}public virtual void SetDefaults(){}public virtual void OnHitByProjectile(Terraria.Projectile projectile,Terraria.NPC.HitInfo hit,int damage){}public virtual void HitEffect(Terraria.NPC.HitInfo hit){}public virtual bool CanHitPlayer(Terraria.Player target,ref int cooldownSlot)=>true;public virtual void OnHitPlayer(Terraria.Player target,Terraria.Player.HurtInfo hit){}public virtual void AI(){}public virtual void PostAI(){}public virtual Microsoft.Xna.Framework.Color? GetAlpha(Microsoft.Xna.Framework.Color color)=>null;public virtual void SetBestiary(Terraria.GameContent.Bestiary.BestiaryDatabase database,Terraria.GameContent.Bestiary.BestiaryEntry entry){}public virtual int SpawnNPC(int tileX,int tileY)=>0;public virtual float SpawnChance(NPCSpawnInfo info)=>0;public virtual void ModifyNPCLoot(Terraria.GameContent.ItemDropRules.NPCLoot loot){}public virtual void FindFrame(int height){}}public class NPCSpawnInfo {public Terraria.Player Player=new();}public static class ModContent {public static int ProjectileType<T>()=>1;public static int ItemType<T>()=>1;}}
namespace Terraria.GameContent.Bestiary {public class BestiaryDatabase {} public class BestiaryEntry {public List<object> Info=new();}public class FlavorTextBestiaryInfoElement(string text){public string Text=text;}}
namespace Terraria.GameContent.ItemDropRules {public class NPCLoot {public void Add(object rule){}}public static class ItemDropRule {public static object Common(int type,int chance,int min=1,int max=1)=>new();}}
namespace XianXia.Common.Animation {public static class NpcFrameAnimator {public const int EnemyFrameCount=4;public static void Animate(Terraria.NPC npc,int height,int count,int ticks){}}}
namespace XianXia.Common.Systems {public static class EnemySpawnRules {public static bool Allows(string name,bool hard,bool plant,bool golem,bool moon)=>true;}}
namespace XianXia.Content.Biomes {public class FallenHeavenPalaceBiome {}}
namespace XianXia.Content.Projectiles {public class BossSpiritBoltProjectile {}}
namespace XianXia.Content.Items.HandGenerated {public class BrokenHeavenJade {}}
namespace XianXia.Content.Items.Materials {public class HeavenDaoFragment {}}

namespace Microsoft.Xna.Framework {public static class MathHelper {public static float Lerp(float a,float b,float amount)=>a+(b-a)*amount;public static float ToRadians(float degrees)=>degrees*MathF.PI/180;public const float TwoPi=MathF.PI*2;}}
namespace Terraria {public static class Dust {public static int Calls;public static Microsoft.Xna.Framework.Vector2 LastPosition;public static void NewDust(Microsoft.Xna.Framework.Vector2 p,int width,int height,int type,float vx,float vy,int alpha=0,object color=null,float scale=1){Calls++;LastPosition=p;}}}
namespace Terraria.ID {public static class BuffID {public const int Poisoned=20,Slow=32,OnFire3=323;}public static class DustID {public const int Grass=1,Poisoned=2,GoldCoin=3,Electric=4,Stone=5,Torch=6,MagicMirror=7;}}
namespace XianXia.Content.Biomes {public class GreenwoodHerbGardenBiome {}}
namespace XianXia.Content.Projectiles {public class SpiritBoltProjectile {}}
namespace XianXia.Content.Items.HandGenerated {public class SpiritHerbRoot {} public class HerbDew {} public class CinnabarPowder {}}
namespace XianXia.Content.Items.Materials {public class GreenwoodRoot {}}

namespace XianXia.Content.Items.HandGenerated {public class BrokenSwordIntent {}}

namespace XianXia.Content.Biomes {public class TenThousandSectsRuinsBiome {}}
namespace XianXia.Content.Items.Materials {public class SectTrialToken {}}

namespace XianXia.Content.Items.HandGenerated {public class TornScrollPage {}}

namespace XianXia.Content.Biomes {public class ThunderMarshCloudsBiome {}}
namespace XianXia.Content.Items.HandGenerated {public class ThunderPatternFeather {}}
namespace XianXia.Content.Items.Materials {public class TribulationCloudDew {}}

namespace XianXia.Content.Biomes {public class StarAbyssRiftBiome {}}
namespace XianXia.Content.Items.Materials {public class StarEclipseCrystal {}}

namespace Terraria {public static class Lighting {public static int Calls;public static void AddLight(Microsoft.Xna.Framework.Vector2 center,float r,float g,float b)=>Calls++;}}
namespace XianXia.Content.Biomes {public class MoonboneAbyssBiome {}}
namespace XianXia.Content.Items.Materials {public class Moonbone {}}
namespace XianXia.Content.Items.HandGenerated {public class AbyssDust {}public class DarkBlueSpiritFluid {}public class ColdMoonDust {}}

namespace XianXia.Content.Items.HandGenerated {public class BrokenDecreeItem {}}

namespace XianXia.Content.Biomes {public class ShallowSpiritVeinsBiome {}}
namespace XianXia.Content.Items.Materials {public class LowGradeSpiritStone {}public class SpiritGel {}}

namespace XianXia.Content.Biomes {public class SunkenFurnaceVeinBiome {}}
namespace XianXia.Content.Items.Materials {public class ArtifactBlankShard {}public class FurnaceSlagIron {}}

namespace Terraria {public class RandomStub {public float Value;public int Calls;public float NextFloat(float min,float max){Calls++;return (min+max)/2;}public float NextFloat(){Calls++;return Value;}}}
namespace XianXia.Content.Projectiles {public class EnemySpiritBoltProjectile {}}

namespace XianXia.Content.Items.Materials {public class DaoSeveringDust {}}
namespace XianXia.Content.Items.HandGenerated {public class ArchiveRemnantLight {}}

namespace Terraria {public static class Collision {public static bool Blocked,LineBlocked;public static int Calls;public static Microsoft.Xna.Framework.Vector2 LastPosition;public static bool SolidCollision(Microsoft.Xna.Framework.Vector2 position,int width,int height){Calls++;LastPosition=position;return Blocked;}
public static float ClearLineDistance = float.PositiveInfinity;
public static bool CanHitLine(Microsoft.Xna.Framework.Vector2 position,int width,int height,Microsoft.Xna.Framework.Vector2 targetPosition,int targetWidth,int targetHeight)
    => !LineBlocked && Microsoft.Xna.Framework.Vector2.Distance(position, targetPosition) <= ClearLineDistance;}}
namespace XianXia.Content.Projectiles {public partial class TribulationWarningLineProjectile {}}
namespace XianXia.Content.Items.HandGenerated {public class SingingThunderStoneItem {}}

namespace XianXia.Content.Items.HandGenerated {public class FurnaceCharcoal {}}

namespace XianXia.Content.NPCs.Enemies {public partial class ArchivedImmortalSoul{private bool SynchronizeSummonTarget()=>true;private bool HasValidSummonTargetForShot=>true;}public partial class IronShardSpirit{private bool SynchronizeSummonTarget()=>true;private bool HasFinishedSummonWarning()=>true;private bool UsesDashWarning=>true;}}

namespace XianXia.Content.NPCs.Enemies {public partial class TribulationCloudling{private bool SynchronizeSummonTarget()=>true;}}

namespace XianXia.Content.NPCs.Enemies{public partial class ObsessedSwordCultivator{private bool SynchronizeSummonTarget()=>true;private void WriteSummonBinding(System.IO.BinaryWriter writer){}private void ReadSummonBinding(System.IO.BinaryReader reader){}}}

namespace XianXia.Content.NPCs.Enemies{public partial class HerbGardenVineSpirit{private bool SynchronizeSummonTarget()=>true;}}

namespace XianXia.Content.NPCs.Enemies{public partial class CelestialPuppet{private bool SynchronizeSummonTarget()=>true;private bool UsesChargeWarning=>true;}}

namespace Terraria {public static class NetMessage {public static List<(int Message,int Target,int Owner,int Buff,int Time)> Sent=new();public static void SendData(int message,int target,int excluded,object text,int owner,float buff,float time)=>Sent.Add((message,target,owner,(int)buff,(int)time));}}
namespace Terraria.ID {public static class MessageID {public const int AddPlayerBuff=55;}}
namespace XianXia.Common.Systems
{
    internal static class HeavenTabletGuardPush
    {
        internal static readonly List<(Terraria.Player Target, Microsoft.Xna.Framework.Vector2 Impulse)> Sent = new();
        internal static void Send(Terraria.Player target, Microsoft.Xna.Framework.Vector2 impulse) => Sent.Add((target, impulse));
    }
}

namespace Terraria.DataStructures { public class EntitySource_SpawnNPC {} }
