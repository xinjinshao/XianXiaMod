namespace Microsoft.Xna.Framework { public record struct Vector2(float X,float Y){public float LengthSquared()=>X*X+Y*Y;public float ToRotation()=>MathF.Atan2(Y,X);public static float DistanceSquared(Vector2 a,Vector2 b){float x=a.X-b.X,y=a.Y-b.Y;return x*x+y*y;}public static Vector2 Zero=>new(0,0);public static Vector2 operator +(Vector2 a,Vector2 b)=>new(a.X+b.X,a.Y+b.Y);public static Vector2 operator -(Vector2 a,Vector2 b)=>new(a.X-b.X,a.Y-b.Y);public static Vector2 operator *(Vector2 a,float b)=>new(a.X*b,a.Y*b);} public record struct Rectangle(int X,int Y,int Width,int Height); public struct Color{public static Color OrangeRed=>new();public static Color Cyan=>new();public static Color MediumPurple=>new();public static Color operator *(Color c,float value)=>c;} public static class MathHelper{public const float PiOver2=MathF.PI/2;public static float Clamp(float value,float min,float max)=>Math.Clamp(value,min,max);public static float Lerp(float a,float b,float t)=>a+(b-a)*t;} }
namespace Terraria { public class Projectile {public Terraria.ModLoader.DamageClass DamageType;public int aiStyle,width,height,penetrate,timeLeft,alpha,damage,owner;public bool hostile,friendly,tileCollide,ignoreWater,hide,netImportant,netUpdate;public float rotation;public Microsoft.Xna.Framework.Vector2 position,Center,velocity;public Terraria.DataStructures.IEntitySource GetSource_FromThis()=>new Terraria.DataStructures.EntitySource_Parent(this);public static int Spawned;public static object LastSource;public static Microsoft.Xna.Framework.Vector2 LastSpawnPosition;public static int NewProjectile(object source,Microsoft.Xna.Framework.Vector2 p,Microsoft.Xna.Framework.Vector2 v,int type,int damage,float knockback,int owner){LastSource=source;LastSpawnPosition=p;Spawned++;return 0;}}public class Player{public Terraria.DataStructures.IEntitySource GetSource_FromThis()=>new Terraria.DataStructures.EntitySource_Parent(this);public Microsoft.Xna.Framework.Rectangle Hitbox=>new((int)Center.X-10,(int)Center.Y-21,20,42);public int whoAmI;public XianXia.Common.Players.XianXiaPlayer Cultivation=new();public T GetModPlayer<T>()=>(T)(object)Cultivation;public bool active=true,dead,ghost;public Microsoft.Xna.Framework.Vector2 Center,velocity; public int BuffCalls,Duration;public struct HurtInfo{} public void AddBuff(int type,int time){BuffCalls++;Duration=time;}}public static class Main { public static int maxNPCs=20,maxPlayers=2,maxTilesX=8400,maxTilesY=2400;public static NPC[] npc=Array.Empty<NPC>();public static Player[] player=[new(),new()];public static Player LocalPlayer=>player[0];public static int netMode;public static bool dedServ;public static RandomStub rand=new();public static Microsoft.Xna.Framework.Vector2 screenPosition;public static Microsoft.Xna.Framework.Graphics.SpriteBatch spriteBatch=new();}public class RandomStub{public int Calls;public bool NextBool(int n){Calls++;return true;}}public class Dust{public bool noGravity;public Microsoft.Xna.Framework.Vector2 velocity;public static int Calls;public static int NewDust(Microsoft.Xna.Framework.Vector2 p,int w,int h,int type,float Scale){Calls++;return 0;}public static Dust NewDustDirect(Microsoft.Xna.Framework.Vector2 p,int w,int h,int type){Calls++;return new();}}public static class Collision{public static bool Blocked;public static bool CanHitLine(Microsoft.Xna.Framework.Vector2 a,int w,int h,Microsoft.Xna.Framework.Vector2 b,int w2,int h2)=>!Blocked;}public static class Lighting{public static int Calls;public static void AddLight(Microsoft.Xna.Framework.Vector2 p,float r,float g,float b)=>Calls++;}}
namespace Terraria.ID{public static class ProjectileID { public static class Sets { public static int[] DrawScreenCheckFluff = [480, 480]; } } public static class DustID{public const int GemAmethyst=1,Electric=2,GemSapphire=3,GemEmerald=4;}public static class NetmodeID{public const int MultiplayerClient=1,Server=2;}}
namespace Terraria.ModLoader{public class ModProjectile{public int Type => 1; public virtual void SetStaticDefaults(){} public Terraria.Projectile Projectile=new();public virtual void OnSpawn(Terraria.DataStructures.IEntitySource source){}public virtual string Texture=>"";public virtual void SetDefaults(){}public virtual void AI(){}public virtual bool? CanDamage()=>null;public virtual bool? Colliding(Microsoft.Xna.Framework.Rectangle p,Microsoft.Xna.Framework.Rectangle t)=>null;public virtual void OnHitPlayer(Terraria.Player p,Terraria.Player.HurtInfo i){}public virtual void OnKill(int timeLeft){}public virtual bool CanHitPlayer(Terraria.Player p)=>true;public virtual bool? CanHitNPC(Terraria.NPC target)=>null;public virtual void SendExtraAI(System.IO.BinaryWriter w){}public virtual void ReceiveExtraAI(System.IO.BinaryReader r){}public virtual bool PreDraw(ref Microsoft.Xna.Framework.Color c)=>true;}public static class ModContent{public static T GetInstance<T>() where T:new()=>new T();public static int BuffType<T>()=>1;public static int ProjectileType<T>()=>2;}}
namespace XianXia.Content.Buffs{public class SpiritualPressureDisorderBuff{}}


namespace Microsoft.Xna.Framework.Graphics
{
    public enum SpriteEffects { None }
    public class SpriteBatch
    {
        public List<Microsoft.Xna.Framework.Rectangle> Boxes = new();
        public Microsoft.Xna.Framework.Vector2 LastPosition, LastScale;
        public void Draw(object texture, Microsoft.Xna.Framework.Rectangle box, Microsoft.Xna.Framework.Color color) => Boxes.Add(box);
        public void Draw(object texture, Microsoft.Xna.Framework.Vector2 pos, object source, Microsoft.Xna.Framework.Color color,
            float angle, Microsoft.Xna.Framework.Vector2 origin, Microsoft.Xna.Framework.Vector2 scale, SpriteEffects effects, float depth)
        {
            LastPosition = pos;
            LastScale = scale;
            Boxes.Add(new((int)pos.X, (int)pos.Y, (int)scale.X, (int)scale.Y));
        }
    }
}
namespace Terraria.GameContent {public static class TextureAssets{public static Asset MagicPixel=new();public class Asset{public object Value=>new();}}}

namespace Terraria{public partial class NPC{public Terraria.DataStructures.IEntitySource GetSource_FromAI()=>new Terraria.DataStructures.EntitySource_Parent(this);public bool active=true,netUpdate;public int life=100,target,whoAmI,type=9;public Microsoft.Xna.Framework.Vector2 Center,velocity;public Terraria.ModLoader.ModNPC ModNPC=new();}}
namespace Terraria.ModLoader{public class ModNPC{}}
namespace XianXia.Content.NPCs.Enemies
{
    public class HerbGardenVineSpirit : Terraria.ModLoader.ModNPC
    {
        public bool HasValidSummonTargetForShot { get; set; } = true;
    }
    public class CelestialPuppet : Terraria.ModLoader.ModNPC
    {
        public bool HasValidSummonTargetForShot { get; set; } = true;
    }
    public class ArchivedImmortalSoul : Terraria.ModLoader.ModNPC
    {
        public bool HasValidSummonTargetForShot { get; set; } = true;
    }
    public class TribulationCloudling : Terraria.ModLoader.ModNPC
    {
        public bool HasValidSummonTargetForShot { get; set; } = true;
    }
}
namespace Terraria.DataStructures{public interface IEntitySource{}public class EntitySource_Parent(object entity):IEntitySource{public object Entity=entity;}public class NaturalSource:IEntitySource{}}

namespace XianXia.Common.Players{public class XianXiaPlayer{public int tribulationTimer;public long TribulationSession=1;}}

namespace Terraria.ModLoader {public class DamageClass{public static DamageClass Generic=new();}}

namespace XianXia.Content.NPCs.Bosses{public class OldHeavenDaoCore:Terraria.ModLoader.ModNPC{public const int ArchiveShieldTicks=1800;public Terraria.NPC NPC;public long ArchiveSession=1;public bool ArchiveShieldActive=true;}}

namespace Terraria{public static class CombatText{public static int Calls;public static string LastText;public static void NewText(Microsoft.Xna.Framework.Rectangle rect,Microsoft.Xna.Framework.Color c,string text){Calls++;LastText=text;}}}
namespace Terraria.Localization{public static class Language{public static string GetTextValue(string key)=>key;}}

namespace Terraria { public partial class NPC { public XianXia.Common.Systems.NpcEncounterIdentity Identity=new();public XianXia.Common.Systems.HeartDemonStats Heart=new(); public XianXia.Common.Systems.SpiritTideEnemies Tide=new(); public bool TryGetGlobalNPC<T>(out T state) where T:Terraria.ModLoader.GlobalNPC {state=Identity as T ?? Heart as T ?? Tide as T;return state!=null;} } }
namespace Terraria.ModLoader.IO {public class BitWriter {} public class BitReader {}}
namespace Terraria.ModLoader {public class GlobalNPC {public virtual bool InstancePerEntity=>false;public virtual void SetDefaults(Terraria.NPC npc){} public virtual void SendExtraAI(Terraria.NPC npc,IO.BitWriter bits,System.IO.BinaryWriter writer){} public virtual void ReceiveExtraAI(Terraria.NPC npc,IO.BitReader bits,System.IO.BinaryReader reader){}} public class ModSystem {public virtual void ClearWorld(){} public virtual void OnWorldLoad(){} public virtual void OnWorldUnload(){}}}

namespace Terraria.Audio {
 public record struct SoundStyle { public string Identifier { get; init; } public float Volume { get; init; } public int MaxInstances { get; init; } }
 public static class SoundEngine { public static int Calls; public static SoundStyle LastStyle; public static Microsoft.Xna.Framework.Vector2 LastPosition; public static void PlaySound(SoundStyle style,Microsoft.Xna.Framework.Vector2 position) { Calls++; LastStyle=style;LastPosition=position; } }
}
namespace Terraria.ID { public static class SoundID { public static Terraria.Audio.SoundStyle Item15 => new(); } }

namespace XianXia.Common.Systems { public class SpiritTideEnemies:Terraria.ModLoader.GlobalNPC {public bool CanAttack=true;} public class HeartDemonStats:Terraria.ModLoader.GlobalNPC { public bool IsHeartDemon;public Terraria.Player Caster;public bool IsSourceValid(Terraria.NPC npc)=>true;public bool TryGetLivingOwner(Terraria.NPC npc,out Terraria.Player caster){caster=Caster;return caster!=null&&caster.active&&!caster.dead;} } }
