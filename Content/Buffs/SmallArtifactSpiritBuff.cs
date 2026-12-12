using Terraria;
using Terraria.ModLoader;
using XianXia.Common.Systems;
using XianXia.Content.Projectiles;

namespace XianXia.Content.Buffs;

public class SmallArtifactSpiritBuff : ModBuff
{
    public override string Texture => "XianXia/Content/Items/HandGenerated/SmallArtifactPendant";
    public override void SetStaticDefaults() { Main.buffNoSave[Type] = true; Main.buffNoTimeDisplay[Type] = true; }
    public override void Update(Player player, ref int buffIndex)
    {
        if (SpiritSummonRequirements.ShouldMaintainBuff(player, ModContent.ProjectileType<SmallArtifactSpirit>()))
            player.buffTime[buffIndex] = 18000;
        else { player.DelBuff(buffIndex); buffIndex--; }
    }
}
