using Terraria.ModLoader;
using XianXia.Common.Projectiles;
namespace XianXia.Content.Projectiles;
public class SmallTabletPetProjectile : OwnerBoundVanityPet {
    protected override int PetBuff => ModContent.BuffType<global::XianXia.Content.Buffs.SmallTabletPetBuff>();
}
