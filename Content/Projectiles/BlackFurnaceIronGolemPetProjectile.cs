using Terraria.ModLoader;
using XianXia.Common.Projectiles;
namespace XianXia.Content.Projectiles;
public class BlackFurnaceIronGolemPetProjectile : OwnerBoundVanityPet {
    protected override int PetBuff => ModContent.BuffType<global::XianXia.Content.Buffs.BlackFurnaceIronGolemPetBuff>();
}
