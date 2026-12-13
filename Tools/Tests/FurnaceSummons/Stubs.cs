namespace Microsoft.Xna.Framework{public record struct Vector2(float X,float Y){public float LengthSquared()=>X*X+Y*Y;public static Vector2 Zero=>new(0,0);public static float DistanceSquared(Vector2 a,Vector2 b){float x=a.X-b.X,y=a.Y-b.Y;return x*x+y*y;}}}
namespace Terraria {public class Item{}public class Projectile{}
 public class Player{public bool active=true,dead,ghost;public Microsoft.Xna.Framework.Vector2 Center,velocity;public Microsoft.Xna.Framework.Vector2 position=>Center;public int width=20,height=42;}
 public class NPC{private readonly XianXia.Common.Systems.HeartDemonStats heartDemon=new();public T GetGlobalNPC<T>()=>(T)(object)heartDemon;public Microsoft.Xna.Framework.Vector2 position=>Center;public int width=32,height=32;public bool active,netUpdate;public int life=100,type,target,whoAmI,damage=22;public Terraria.ModLoader.ModNPC ModNPC;public float[] ai=new float[4];public Microsoft.Xna.Framework.Vector2 Center,velocity;public object GetSource_FromAI()=>this;
 public static int Calls,FailureResult=int.MinValue;public static int NewNPC(object source,int x,int y,int type,float ai0){Calls++;if(FailureResult!=int.MinValue)return FailureResult;for(int index=0;index<Main.maxNPCs;index++){if(Main.npc[index].active)continue;Main.npc[index]=new(){active=true,whoAmI=index,type=type,Center=new(x,y)};Main.npc[index].ai[0]=ai0;return index;}return Main.maxNPCs;}}
 public static class Main{public static int netMode,maxNPCs=20,maxPlayers=2;public static NPC[] npc=Array.Empty<NPC>();public static Player[] player=[new(),new()];public static IEnumerable<NPC> ActiveNPCs=>npc.Where(n=>n.active);public static RandomStub rand=new();}
 public class RandomStub{public int Calls;public int Next(int min,int max){Calls++;return (min+max-1)/2;}}
 public static class Collision { public static bool Blocked; public static bool CanHitLine(Microsoft.Xna.Framework.Vector2 a,int aw,int ah,Microsoft.Xna.Framework.Vector2 b,int bw,int bh)=>!Blocked; }
}
namespace XianXia.Common.Systems {public class HeartDemonStats {public bool IsHeartDemon;}}
namespace Terraria.ID{public static class NetmodeID{public const int MultiplayerClient=1,Server=2;}}
namespace Terraria.ModLoader{public class ModNPC{public Terraria.NPC NPC=new();public virtual void OnSpawn(Terraria.DataStructures.IEntitySource source){}public virtual bool PreAI()=>true;public virtual bool CheckDead()=>true;public virtual bool PreKill()=>true;public virtual bool? CanBeHitByItem(Terraria.Player player,Terraria.Item item)=>null;public virtual bool? CanBeHitByProjectile(Terraria.Projectile projectile)=>null;public virtual bool CanHitPlayer(Terraria.Player target,ref int cooldownSlot)=>true;public virtual bool CanHitNPC(Terraria.NPC target)=>true;public virtual void SendExtraAI(System.IO.BinaryWriter writer){}public virtual void ReceiveExtraAI(System.IO.BinaryReader reader){}}public static class ModContent{public static int NPCType<T>()=>7;}}
namespace XianXia.Content.NPCs.Bosses{public partial class BlackFurnaceIronGolem:Terraria.ModLoader.ModNPC{}}
namespace XianXia.Content.NPCs.Enemies{public partial class IronShardSpirit:Terraria.ModLoader.ModNPC{
    internal bool DashAllowsContact => true;
    internal void WriteDashWarning(System.IO.BinaryWriter writer) => writer.Write((byte)0);
    internal void ReadDashWarning(System.IO.BinaryReader reader) => reader.ReadByte();
    private void ClearDashWarning() { }
}}

namespace Terraria.DataStructures{public interface IEntitySource{}public class EntitySource_Parent(object entity):IEntitySource{public object Entity=entity;}public class NaturalSource:IEntitySource{}}
namespace Terraria.ID{public static class MessageID{public const int SyncNPC=23;}}
namespace Terraria{public static class NetMessage{public static int Calls;public static void SendData(int message,int number){Calls++;}}}

namespace XianXia.Content.NPCs.Bosses{public partial class MoonboneImmortal:Terraria.ModLoader.ModNPC{}}
namespace XianXia.Content.NPCs.Enemies{public partial class ArchivedImmortalSoul:Terraria.ModLoader.ModNPC{
    internal void WriteShotWarning(System.IO.BinaryWriter writer) => writer.Write((byte)0);
    internal void ReadShotWarning(System.IO.BinaryReader reader) => reader.ReadByte();
    private void ClearShotWarning() { }
}}

namespace XianXia.Content.NPCs.Bosses{public partial class TribulationCloudAvatar:Terraria.ModLoader.ModNPC{}}
namespace XianXia.Content.NPCs.Enemies{public partial class TribulationCloudling:Terraria.ModLoader.ModNPC{}}

namespace XianXia.Content.NPCs.Bosses{public partial class FormlessSwordSoul:Terraria.ModLoader.ModNPC{}}
namespace XianXia.Content.NPCs.Enemies{public partial class ObsessedSwordCultivator:Terraria.ModLoader.ModNPC{public override void SendExtraAI(System.IO.BinaryWriter writer)=>WriteSummonBinding(writer);public override void ReceiveExtraAI(System.IO.BinaryReader reader)=>ReadSummonBinding(reader);}}

namespace XianXia.Content.NPCs.Bosses{public partial class GreenwoodMedicineKingEcho:Terraria.ModLoader.ModNPC{}}
namespace XianXia.Content.NPCs.Enemies
{
    public partial class HerbGardenVineSpirit : Terraria.ModLoader.ModNPC
    {
        private const int WarningDuration = 25;
        private int shotWarning;
        private Microsoft.Xna.Framework.Vector2 shotDirection;
    }
}

namespace XianXia.Content.NPCs.Bosses{public partial class BrokenHeavenInspector:Terraria.ModLoader.ModNPC{public override void SendExtraAI(System.IO.BinaryWriter writer)=>writer.Write(SummonSession);public override void ReceiveExtraAI(System.IO.BinaryReader reader){long received=reader.ReadInt64();summonSession=received>0?received:0;}}}
namespace XianXia.Content.NPCs.Enemies{public partial class CelestialPuppet:Terraria.ModLoader.ModNPC{
    internal bool ChargeAllowsContact => true;
    internal void WriteChargeWarning(System.IO.BinaryWriter writer) => writer.Write((byte)0);
    internal void ReadChargeWarning(System.IO.BinaryReader reader) => reader.ReadByte();
    private void ClearChargeWarning() { }
}}
